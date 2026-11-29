"""Exercise actual CyEngineHub packages with CyInstaller's isolated local-release backend."""
import argparse
from contextlib import closing
import ctypes
import hashlib
import json
import os
from pathlib import Path
import shutil
import sqlite3
import subprocess
import tempfile
import time
import zipfile

parser = argparse.ArgumentParser()
parser.add_argument('--first', type=Path, required=True)
parser.add_argument('--next', type=Path, required=True)
parser.add_argument('--cli', type=Path, required=True)
parser.add_argument('--work', type=Path, required=True)
parser.add_argument('--resume', action='store_true', help='Continue rollback/103/uninstall after a completed update in this test sandbox')
parser.add_argument('--app-host', type=Path, help='Test-only host for the real application update commands')
parser.add_argument('--legacy', type=Path, help='Previously built Ed25519 release: verify downgrade refusal')
args = parser.parse_args()
repo = Path(__file__).resolve().parents[2]
work = args.work.resolve()
temporary_root = (Path(tempfile.gettempdir()) / 'CyEngineHub-release-qa').resolve()
temporary_work = temporary_root in work.parents
if (repo / 'artifacts' not in work.parents and not temporary_work) or (work.exists() and not args.resume) or (args.resume and not work.exists()):
    raise SystemExit('Use a new work directory under repository artifacts or the dedicated temporary CyEngineHub-release-qa directory.')
minimum_free = (1536 * 1024**2) if args.resume else (6 * 1024**3)
if shutil.disk_usage(temporary_root.parent if temporary_work else repo).free < minimum_free:
    raise SystemExit('Insufficient free disk space for the complete acceptance test; free generated artifacts first.')
work.mkdir(parents=True, exist_ok=args.resume)
sandbox = work / 'sandbox'
release_root = work / 'releases'
install = sandbox / 'LocalAppData/Programs/CyEngineHub-QA'
env = dict(os.environ, CYI_SANDBOX=str(sandbox), CYI_RELEASES_DIR=str(release_root), CYI_TEST_NO_ELEVATION='1')
app_id = 'mrmybal.cyenginehub'
ctypes.windll.kernel32.OpenProcess.restype = ctypes.c_void_p
ctypes.windll.kernel32.QueryFullProcessImageNameW.argtypes = [ctypes.c_void_p, ctypes.c_ulong, ctypes.c_wchar_p, ctypes.POINTER(ctypes.c_ulong)]
ctypes.windll.kernel32.TerminateProcess.argtypes = [ctypes.c_void_p, ctypes.c_uint]
ctypes.windll.kernel32.CloseHandle.argtypes = [ctypes.c_void_p]
checks = []
def check(ok, message):
    if not ok: raise AssertionError(message)
    checks.append(message)
    print('PASS ' + message, flush=True)
def run(executable, argv, accepted=(0,), timeout=900):
    log_path = work / ('engine-command-' + str(time.time_ns()) + '.log')
    with log_path.open('w', encoding='utf-8') as output:
        p = subprocess.Popen([str(executable), *argv], env=env, stdout=output, stderr=output, stdin=subprocess.PIPE)
        try:
            exit_code = p.wait(timeout=timeout)
        except subprocess.TimeoutExpired:
            # Request cancellation; never kill the engine during an atomic apply step.
            try:
                p.stdin.write(b'{"cmd":"cancel"}\n'); p.stdin.flush()
            except (OSError, BrokenPipeError): pass
            exit_code = p.wait()
        finally:
            p.stdin.close()
    text = log_path.read_text(encoding='utf-8-sig', errors='replace')
    result = None
    for line in text.splitlines():
        try:
            obj = json.loads(line)
            if obj.get('type') == 'result': result = obj
        except (ValueError, AttributeError): pass
    if exit_code not in accepted:
        raise AssertionError(f'Engine code {exit_code}: {result or text[-1500:]}')
    return exit_code, result

def cli(*argv, accepted=(0,)):
    return run(args.cli, ['--json', *argv, '--app', app_id], accepted)
def marker(): return json.loads((install / '_cyinstall/app-install.json').read_text(encoding='utf-8-sig'))
def digest(path): return hashlib.sha256(path.read_bytes()).hexdigest()
def processes(directory=None):
    executable = str((directory or install) / 'CyEngineHub.Desktop.exe').replace("'", "''")
    command = f"ConvertTo-Json -Compress -InputObject @(Get-CimInstance Win32_Process -Filter \"Name='CyEngineHub.Desktop.exe'\" | Where-Object {{ $_.ExecutablePath -eq '{executable}' }} | Select-Object ProcessId,CommandLine)"
    p = subprocess.run(['powershell.exe', '-NoProfile', '-Command', command], capture_output=True, text=True, timeout=30)
    return json.loads(p.stdout) if p.stdout.strip() else []
def stop_test_processes(directory=None):
    # Terminate only the dedicated test executable after confirming its absolute image path.
    for p in processes(directory):
        pid = int(p['ProcessId'])
        handle = ctypes.windll.kernel32.OpenProcess(0x1000 | 1, False, pid)
        if not handle: continue
        try:
            buffer = ctypes.create_unicode_buffer(32768); size = ctypes.c_ulong(len(buffer))
            if ctypes.windll.kernel32.QueryFullProcessImageNameW(handle, 0, buffer, ctypes.byref(size)):
                if Path(buffer.value).resolve() == ((directory or install) / 'CyEngineHub.Desktop.exe').resolve():
                    ctypes.windll.kernel32.TerminateProcess(handle, 0)
        finally: ctypes.windll.kernel32.CloseHandle(handle)
    time.sleep(0.5)

if args.resume:
    versions = [json.loads((source / 'update.json').read_text())['version'] for source in (args.first, args.next)]
else:
    versions = []
    for source in (args.first, args.next):
        update = json.loads((source / 'update.json').read_text())
        version = update['version']; versions.append(version)
        target = release_root / 'MrMybal/CyEngineHub' / ('v' + version)
        shutil.copytree(source, target)
        with zipfile.ZipFile(target / update['assets']['win-x64']['payload']['file']) as archive:
            names = archive.namelist()
            check('CyEngineHub.Desktop.exe' in names and 'cimgui.dll' in names, f'{version}: actual desktop and SDK bridge in payload')
            check(not any(n.startswith(('_cyinstall/', 'Updater/')) for n in names), f'{version}: no fabricated receipt or legacy helper')
        for line in (target / 'SHA256SUMS.txt').read_text().splitlines():
            expected, filename = line.split('  ', 1)
            check(digest(target / filename) == expected, f'{version}: verified asset {filename}')
first, following = versions
first_dir = release_root / 'MrMybal/CyEngineHub' / ('v' + first)
next_dir = release_root / 'MrMybal/CyEngineHub' / ('v' + following)
if not args.resume:
    setup = first_dir / f'CyEngineHub-{first}-win-x64-setup.exe'
    # First install refuses an occupied destination before touching the sentinel.
    occupied = sandbox / 'occupied'
    occupied.mkdir(parents=True)
    (occupied / 'keep.txt').write_text('preserve')
    code, _ = run(setup, ['--silent', '--dir', str(occupied)], accepted=(2,))
    check(code == 2 and (occupied / 'keep.txt').read_text() == 'preserve', 'occupied destination refused without data loss')
    run(setup, ['--silent', '--dir', str(install)])
    check(marker()['version'] == first, 'real offline setup creates the installation and engine registration')
    check((install / '_cyinstall/cyinstall.exe').is_file(), 'installed engine exists')
    regular_payload = json.loads((first_dir / 'update.json').read_text())['assets']['win-x64']['payload']['file']
    with zipfile.ZipFile(first_dir / regular_payload) as payload_archive:
        mismatches = []
        for entry in payload_archive.infolist():
            if entry.is_dir(): continue
            installed_file = install / entry.filename
            if not installed_file.is_file() or digest(installed_file) != hashlib.sha256(payload_archive.read(entry)).hexdigest():
                mismatches.append(entry.filename)
        check(not mismatches, 'actual setup extracts the complete audited payload byte for byte: ' + str(mismatches))
    # Representative application preferences and user files, never included in the payload.
    (install / 'portable.flag').write_text('')
    data = install / 'Data'; data.mkdir()
    with closing(sqlite3.connect(data / 'cyenginehub.db')) as db, db:
        db.execute('CREATE TABLE settings (key TEXT PRIMARY KEY NOT NULL, value TEXT NOT NULL)')
        db.executemany('INSERT INTO settings VALUES (?,?)', [('qa.preserved', 'CyInstaller migration sentinel'), ('updates.autoCheckStable.v1', 'False'), ('ai.mcp.options.v1', '{"AccessProfile":"protected","LocalPort":0}')])
    project = sandbox / 'PersonalProjects/Keep/Keep.uproject'; project.parent.mkdir(parents=True)
    project.write_text('{"FileVersion":3,"Description":"preserve user project"}')
    external = sandbox / 'LocalAppData/CyEngineHub'; external.mkdir(exist_ok=True)
    (external / 'keep-settings.json').write_text('{"retained":true}')
    backup = work / 'external-profile-backup'; shutil.copytree(data, backup)
    check(digest(backup / 'cyenginehub.db') == digest(data / 'cyenginehub.db'), 'independent profile backup verified before migration')
    cli('config', 'set', 'channel', 'beta')
    code, found = cli('check', accepted=(100,))
    check(found['latest_version'] == following, 'engine discovers the next release')
    # GitHub mode has no signature. Corrupt the remotely supplied payload and
    # verify refusal before any installed file is changed.
    payload = next_dir / json.loads((next_dir / 'update.json').read_text())['assets']['win-x64']['payload']['file']
    original_size = payload.stat().st_size
    with payload.open('ab') as stream: stream.write(b'corrupted acceptance payload')
    try:
        cli('update', '--download-only', accepted=(4,))
        check(marker()['version'] == first, 'altered payload refused and installed version preserved')
    finally:
        with payload.open('r+b') as stream: stream.truncate(original_size)
    cli('check', accepted=(100,))
    code, _ = cli('update', '--download-only', accepted=(102,))
    check(code == 102 and marker()['version'] == first, 'download-only verifies payload and does not replace the running version')
    # The actual desktop is relaunched by the engine, using a dedicated portable profile.
    try:
        cli('update', '--apply', '--relaunch', '--relaunch-args=--background')
        check(marker()['version'] == following, 'engine applies the actual next application version')
        deadline = time.monotonic() + 90
        relaunched = False
        while time.monotonic() < deadline:
            found_processes = processes()
            if any('--cy-updated-from ' + first in (p.get('CommandLine') or '') for p in found_processes):
                relaunched = True; break
            time.sleep(0.2)
        check(relaunched, 'actual desktop relaunched with --cy-updated-from')
        state_files = list(sandbox.rglob('startup.json'))
        deadline = time.monotonic() + 90
        while time.monotonic() < deadline and any(p.exists() for p in state_files): time.sleep(0.2)
        check(not any(p.exists() for p in state_files), 'actual desktop confirms startup after loading its data')
    finally: stop_test_processes()
    with closing(sqlite3.connect(data / 'cyenginehub.db')) as db, db:
        check(db.execute("SELECT value FROM settings WHERE key='qa.preserved'").fetchone()[0] == 'CyInstaller migration sentinel', 'application SQLite preferences survive the update')
        check('protected' in db.execute("SELECT value FROM settings WHERE key='ai.mcp.options.v1'").fetchone()[0], 'explicit MCP Protected profile survives the update')
data = install / 'Data'
project = sandbox / 'PersonalProjects/Keep/Keep.uproject'
external = sandbox / 'LocalAppData/CyEngineHub'
check(marker()['version'] == following, 'registered test installation remains on the updated version before rollback')
cli('rollback')
check(marker()['version'] == first and project.exists(), 'rollback restores the prior application and preserves user projects')
# Exercise the engine's real 103 threshold separately from a healthy launch.
cli('update', '--apply')
for _ in range(3): cli('startup')
code, _ = cli('startup', accepted=(103,))
check(code == 103, 'real engine suggests rollback after unconfirmed starts')
cli('rollback')
if args.app_host:
    portable_a = work / 'portable-A'
    portable_b = work / 'portable-B'
    archive = first_dir / f'CyEngineHub-{first}-win-x64-portable.zip'
    for directory in (portable_a, portable_b):
        with zipfile.ZipFile(archive) as source: source.extractall(directory)
        portable_data = directory / 'Data'; portable_data.mkdir(exist_ok=True)
        with closing(sqlite3.connect(portable_data / 'cyenginehub.db')) as db, db:
            db.execute('CREATE TABLE settings (key TEXT PRIMARY KEY NOT NULL, value TEXT NOT NULL)')
            db.executemany('INSERT INTO settings VALUES (?,?)', [
                ('qa.preserved', directory.name), ('updates.autoCheckStable.v1', 'False'),
                ('unreal.editor-bridge.enabled.v1', 'False'),
                ('ai.mcp.options.v1', '{"AccessProfile":"protected","LocalPort":0}')])
        check((directory / '_cyinstall/portable.json').is_file() and not (directory / 'portable.flag').exists(), 'complete portable archive needs no fabricated receipt or legacy flag')
    moved = work / 'Portable moved épreuve'
    shutil.move(portable_a, moved); portable_a = moved
    def portable_cli(directory, *argv, accepted=(0,)):
        return run(directory / '_cyinstall/cyinstall.exe', ['--json', *argv], accepted)
    def portable_receipt(directory):
        return json.loads((directory / '_cyinstall/state/receipt.json').read_text())
    installed_before = {str(p.relative_to(sandbox)): digest(p) for p in sandbox.rglob('receipt.json')}
    other_before = digest(portable_b / '_cyinstall/state/receipt.json')
    portable_cli(portable_a, 'check', accepted=(100,))
    portable_payload = next_dir / json.loads((next_dir / 'update.json').read_text())['assets']['win-x64']['portable_payload']['file']
    size = portable_payload.stat().st_size
    with portable_payload.open('ab') as stream: stream.write(b'corrupted portable acceptance payload')
    try:
        portable_cli(portable_a, 'update', '--download-only', accepted=(4,))
        check(portable_receipt(portable_a)['version'] == first, 'moved portable rejects an altered payload')
    finally:
        with portable_payload.open('r+b') as stream: stream.truncate(size)
    portable_cli(portable_a, 'update', '--download-only', accepted=(102,))
    portable_cli(portable_a, 'update', '--apply')
    portable_cli(portable_a, 'startup'); portable_cli(portable_a, 'confirm')
    check(portable_receipt(portable_a)['version'] == following, 'moved portable updates with its own local engine')
    moved_again = work / 'Portable moved again'
    shutil.move(portable_a, moved_again); portable_a = moved_again
    portable_cli(portable_a, 'rollback')
    check(portable_receipt(portable_a)['version'] == first, 'portable rollback works after a second folder move')
    with closing(sqlite3.connect(portable_a / 'Data/cyenginehub.db')) as db, db:
        check(db.execute("SELECT value FROM settings WHERE key='qa.preserved'").fetchone()[0] == 'portable-A', 'portable Data survives update, move and rollback')
    check(digest(portable_b / '_cyinstall/state/receipt.json') == other_before, 'other portable copy is unchanged')
    check({str(p.relative_to(sandbox)): digest(p) for p in sandbox.rglob('receipt.json')} == installed_before, 'portable updates do not change installed application receipts')
    _, skipped = portable_cli(portable_a, 'check')
    check(skipped['status'] == 'skipped', 'rollback prevents an automatic proposal of the abandoned version')
    portable_cli(portable_a, 'config', 'set', 'skipped_versions', '')
    # Invoke actual commands on the real desktop, with the engine's hidden UI
    # autopilot rather than mouse/keyboard control of the user's desktop.
    host = args.app_host.resolve()
    for suffix in ('.exe', '.dll'):
        shutil.copy2(host.with_suffix(suffix), portable_a / host.with_suffix(suffix).name)
    # The real package supplies the self-contained runtime and dependency graph.
    # A framework-dependent helper config cannot find a shared framework beside
    # the package's local hostfxr, even when .NET is installed on the machine.
    for suffix in ('.deps.json', '.runtimeconfig.json'):
        shutil.copy2(portable_a / ('CyEngineHub.Desktop' + suffix), portable_a / (host.stem + suffix))
    report = work / 'actual-application-command'
    process = subprocess.Popen([str(portable_a / host.name), str(report)], env=env,
        stdout=(work / 'actual-application-command.log').open('w'), stderr=subprocess.STDOUT)
    try:
        exit_code = process.wait(timeout=600)
        if (report / 'failure.txt').exists():
            raise AssertionError((report / 'failure.txt').read_text())
        check(exit_code == 0, 'real application handles the updater normal-close request')
    except subprocess.TimeoutExpired:
        raise AssertionError('Actual application update command timed out; preserve test state for diagnosis')
    deadline = time.monotonic() + 900
    while time.monotonic() < deadline and portable_receipt(portable_a)['version'] != following: time.sleep(.2)
    check((report / 'commands.json').is_file() and not (report / 'failure.txt').exists(), 'real Check now, Later and Install commands delegate to this copy’s engine')
    check(portable_receipt(portable_a)['version'] == following, 'actual application command and real updater UI apply the next version')
    check(len(list((report / 'updater-pages').glob('*.png'))) >= 2, 'real updater pages exercised without desktop takeover')
    portable_cli(portable_a, 'startup'); portable_cli(portable_a, 'confirm')
    check(digest(portable_b / '_cyinstall/state/receipt.json') == other_before, 'actual update command leaves the second portable intact')

if args.legacy:
    legacy_environment = dict(env, CYI_SANDBOX=str(work / 'legacy-sandbox'))
    legacy_install = work / 'legacy-sandbox/Installed'
    legacy_setup = next(args.legacy.glob('*-setup.exe'))
    result = subprocess.run([str(legacy_setup), '--silent', '--dir', str(legacy_install)], env=legacy_environment, capture_output=True, timeout=600)
    check(result.returncode == 0, 'old local signed setup installs in an isolated migration sandbox')
    receipts_before = {str(p): digest(p) for p in (work / 'legacy-sandbox').rglob('receipt.json')}
    result = subprocess.run([str(legacy_install / '_cyinstall/cyinstall.exe'), '--json', 'check', '--app', app_id], env=legacy_environment, capture_output=True, timeout=60)
    # The older engine requests its mandatory signature before inspecting the
    # new verification mode. Missing signature is a specific HTTP 404 (code 5),
    # rather than the current engine's explicit trust-policy error (code 4).
    check(result.returncode == 5 and b'HTTP 404' in result.stdout and b'/update.json.sig' in result.stdout,
          'old Ed25519 engine still requires its expected release signature')
    result = subprocess.run([str(args.cli), '--json', 'check', '--app', app_id], env=legacy_environment, capture_output=True, timeout=60)
    check(result.returncode == 4 and b'cannot change the installed verification mode' in result.stdout,
          'current engine explicitly refuses GitHub-mode downgrade of installed Ed25519 trust')
    signature = next_dir / 'update.json.sig'
    check(not signature.exists(), 'GitHub release has no generated signature')
    try:
        shutil.copy2(args.legacy / 'update.json.sig', signature) # public signature of a different release
        result = subprocess.run([str(legacy_install / '_cyinstall/cyinstall.exe'), '--json', 'check', '--app', app_id], env=legacy_environment, capture_output=True, timeout=60)
        check(result.returncode == 4 and b'signature is invalid' in result.stdout,
              'old engine refuses a non-matching public signature')
    finally: signature.unlink(missing_ok=True)
    check(receipts_before and {str(p): digest(p) for p in (work / 'legacy-sandbox').rglob('receipt.json')} == receipts_before,
          'migration refusals preserve the existing version and trust receipts')

cli('uninstall', '--clean', '--keep', 'config,data', '--yes')
check(project.exists() and (external / 'keep-settings.json').exists(), 'uninstall keeps external configuration and personal projects')
(work / 'result.json').write_text(json.dumps({'passed': len(checks), 'checks': checks, 'versions': versions}, indent=2))
print(f'PASS all {len(checks)} CyInstaller acceptance checks', flush=True)
