"""Real package checks for canonical/custom directories and existing installations."""
import argparse
import ctypes
from ctypes import wintypes
from contextlib import closing
import hashlib
import json
import os
from pathlib import Path
import shutil
import sqlite3
import subprocess
import tempfile
import time
import winreg
import zipfile

parser = argparse.ArgumentParser()
parser.add_argument('--assets', type=Path, required=True)
parser.add_argument('--baseline', type=Path, required=True)
parser.add_argument('--work', type=Path, required=True)
parser.add_argument('--report', type=Path, required=True)
args = parser.parse_args()
work = args.work.resolve()
allowed = (Path(tempfile.gettempdir()) / 'CyEngineHub-release-qa').resolve()
if allowed not in work.parents or work.exists():
    raise SystemExit('Use a fresh fixture under the dedicated temporary CyEngineHub-release-qa directory.')
work.mkdir(parents=True)
args.report.mkdir(parents=True, exist_ok=True)
assets = args.assets.resolve()
baseline = args.baseline.resolve()
app_id = 'mrmybal.cyenginehub'
version = '2.0.0-alpha.48'
setup = assets / f'CyEngineHub-{version}-win-x64-setup.exe'
old_setup = baseline / setup.name
checks = []
backend = work / 'releases/MrMybal/CyEngineHub' / ('v' + version)
shutil.copytree(assets, backend)

def check(ok, label):
    if not ok: raise AssertionError(label)
    checks.append(label)
    (args.report / 'progress.json').write_text(json.dumps({'passed':len(checks),'checks':checks},indent=2))
    print('PASS ' + label, flush=True)

def sha(path):
    with path.open('rb') as stream: return hashlib.file_digest(stream, 'sha256').hexdigest()

def environment(sandbox):
    return dict(os.environ, CYI_SANDBOX=str(sandbox), CYI_RELEASES_DIR=str(work / 'releases'), CYI_TEST_NO_ELEVATION='1')

def run(executable, arguments, sandbox, accepted=(0,)):
    output = args.report / f'engine-{time.time_ns()}.log'
    with output.open('w', encoding='utf-8') as stream:
        process = subprocess.Popen([str(executable), *arguments], env=environment(sandbox), stdin=subprocess.PIPE,
                                   stdout=stream, stderr=subprocess.STDOUT, creationflags=subprocess.CREATE_NO_WINDOW)
        try: code = process.wait(600)
        except subprocess.TimeoutExpired:
            process.stdin.write(b'{"cmd":"cancel"}\n'); process.stdin.flush()
            code = process.wait()  # never kill an updater during a transaction
        finally: process.stdin.close()
    text = output.read_text(encoding='utf-8-sig', errors='replace')
    if code not in accepted: raise AssertionError(f'Engine {code}: {text[-1500:]}')
    results = []
    for line in text.splitlines():
        try:
            value = json.loads(line)
            if value.get('type') == 'result': results.append(value)
        except (ValueError, AttributeError): pass
    return code, results[-1] if results else None

def engine(root, sandbox, *arguments):
    return run(root / '_cyinstall/cyinstall.exe', ['--json', *arguments, '--app', app_id], sandbox)

def has_application_window(process_id):
    found = []
    callback_type = ctypes.WINFUNCTYPE(wintypes.BOOL, wintypes.HWND, wintypes.LPARAM)
    user32 = ctypes.windll.user32
    user32.GetWindowThreadProcessId.argtypes = [wintypes.HWND, ctypes.POINTER(wintypes.DWORD)]
    user32.GetWindowTextW.argtypes = [wintypes.HWND, wintypes.LPWSTR, ctypes.c_int]
    def visit(window, unused):
        owner = wintypes.DWORD()
        user32.GetWindowThreadProcessId(window, ctypes.byref(owner))
        if owner.value == process_id:
            title = ctypes.create_unicode_buffer(256)
            user32.GetWindowTextW(window, title, len(title))
            if 'CyEngineHub' in title.value: found.append(True)
        return True
    user32.EnumWindows.argtypes = [callback_type, wintypes.LPARAM]
    user32.EnumWindows(callback_type(visit), 0)
    return bool(found)

def launch(root, sandbox):
    # The already supported legacy flag isolates the real desktop profile and
    # singleton from personal installations. Engine receipts stay untouched.
    flag = root / 'portable.flag'
    flag.write_text('isolated QA profile')
    data = root / 'Data'; data.mkdir(exist_ok=True)
    database = data / 'cyenginehub.db'
    with closing(sqlite3.connect(database)) as db, db:
        db.execute('CREATE TABLE IF NOT EXISTS settings (key TEXT PRIMARY KEY NOT NULL, value TEXT NOT NULL)')
        db.executemany('INSERT OR REPLACE INTO settings VALUES (?,?)', [
            ('qa.folder', root.name), ('updates.autoCheckStable.v1', 'False'),
            ('unreal.editor-bridge.enabled.v1', 'False'),
            ('ai.mcp.options.v1', '{"AccessProfile":"protected","LocalPort":0}')])
    with (args.report / f'launch-{time.time_ns()}.log').open('w') as stream:
        process = subprocess.Popen([str(root / 'CyEngineHub.Desktop.exe'), '--background'], env=environment(sandbox),
                                   stdout=stream, stderr=subprocess.STDOUT, creationflags=subprocess.CREATE_NO_WINDOW)
        try:
            deadline = time.monotonic() + 60
            initialized = False
            while time.monotonic() < deadline and process.poll() is None:
                with closing(sqlite3.connect(database)) as db:
                    tables = {row[0] for row in db.execute("SELECT name FROM sqlite_master WHERE type='table'")}
                    initialized = {'settings', 'engines', 'projects'} <= tables and db.execute('PRAGMA user_version').fetchone()[0] >= 1
                initialized = initialized and has_application_window(process.pid)
                if initialized: break
                time.sleep(.2)
            check(initialized and process.poll() is None, 'actual desktop starts and initializes its isolated profile in ' + root.name)
        finally:
            if process.poll() is None: process.terminate() # only this owned desktop, not its updater
            process.wait(60)
    with closing(sqlite3.connect(database)) as db:
        check(db.execute("SELECT value FROM settings WHERE key='qa.folder'").fetchone()[0] == root.name,
              'desktop preserves representative preferences')
    flag.unlink()

def metadata(root, sandbox):
    manifest = json.loads((root / '_cyinstall/cyinstaller.json').read_text(encoding='utf-8-sig'))
    marker = json.loads((root / '_cyinstall/app-install.json').read_text(encoding='utf-8-sig'))
    check(marker['app_id'] == app_id and marker['version'] == version, 'identity and version are preserved')
    check(Path(marker['install_dir']).resolve() == root.resolve(), 'engine records the actual chosen installation directory')
    check(manifest['signing']['mode'] == 'github' and manifest['install']['allow_custom_dir'], 'GitHub trust and custom-directory choice are retained')
    key_name = 'Software/CyInstaller-Sandbox/HKCU/Software/Microsoft/Windows/CurrentVersion/Uninstall/' + app_id
    with winreg.OpenKey(winreg.HKEY_CURRENT_USER, key_name.replace('/', '\\'), 0, winreg.KEY_READ | winreg.KEY_WOW64_64KEY) as key:
        check(winreg.QueryValueEx(key, 'DisplayName')[0] == 'CyEngineHub', 'uninstall display name is the real product name')
        check(Path(winreg.QueryValueEx(key, 'InstallLocation')[0]).resolve() == root.resolve(), 'uninstall registration points to the chosen directory')
    check((sandbox / 'StartMenu/CyEngineHub.lnk').is_file() and (sandbox / 'Desktop/CyEngineHub.lnk').is_file(), 'shortcuts use the real product name')
    check(not (sandbox / 'StartMenu/CyEngineHub Desktop.lnk').exists(), 'new setup creates no migration-labelled shortcut')

for custom in (False, True):
    sandbox = work / ('custom-sandbox' if custom else 'default-sandbox')
    root = work / 'custom destination \u00e9/CyEngineHub' if custom else sandbox / 'LocalAppData/Programs/CyEngineHub'
    if not custom:
        root.mkdir(parents=True)
        sentinel = root / 'existing-user-file.txt'; sentinel.write_text('keep')
        run(setup, ['--silent'], sandbox, accepted=(2,))
        check(sentinel.read_text(encoding='utf-8-sig') == 'keep' and not root.with_name('CyEngineHub-CyInstaller').exists(), 'occupied canonical default is refused without suffix fallback')
        sentinel.unlink(); root.rmdir()
    arguments = ['--silent', '--set', 'desktop_shortcut=true']
    if custom: arguments += ['--dir', str(root)]
    run(setup, arguments, sandbox)
    check(root.is_dir(), 'real setup accepts ' + ('a custom path outside Program Files' if custom else 'the unsuffixed per-user default'))
    metadata(root, sandbox)
    profile = sandbox / 'LocalAppData/CyEngineHub'
    profile.mkdir(exist_ok=True)
    preserved = profile / 'retained-settings.json'; preserved.write_text('{"keep":true}')
    expected = sha(preserved)
    marker_before = (root / '_cyinstall/app-install.json').read_bytes()
    launch(root, sandbox)
    readme = root / 'README.md'
    expected_readme = sha(readme)
    readme.write_text('QA: deliberately modified managed documentation')
    payload = assets / json.loads((assets / 'update.json').read_text(encoding='utf-8-sig'))['assets']['win-x64']['payload']['file']
    engine(root, sandbox, 'repair', '--payload', str(payload), '--sha256', sha(payload))
    check(sha(readme) == expected_readme, 'same-version repair restores managed files from the corrected payload')
    _, result = engine(root, sandbox, 'update', '--download-only')
    check(result and result['status'] == 'up_to_date', 'same-version update check keeps the validated application version')
    check((root / '_cyinstall/app-install.json').read_bytes() == marker_before, 'update check does not relocate or rewrite the installation marker')
    engine(root, sandbox, 'uninstall', '--clean', '--keep', 'config,data', '--yes')
    check(sha(preserved) == expected and not (root / '_cyinstall/app-install.json').exists(), 'real uninstall preserves external configuration and removes managed registration')

# An existing managed suffixed installation keeps its receipt/path until the
# user deliberately invokes the supported keep-data uninstall/reinstall flow.
sandbox = work / 'existing-sandbox'
legacy = sandbox / 'LocalAppData/Programs/CyEngineHub-CyInstaller'
canonical = legacy.with_name('CyEngineHub')
run(old_setup, ['--silent'], sandbox)
check(legacy.is_dir(), 'baseline setup reproduces the previously distributed directory')
before = (legacy / '_cyinstall/app-install.json').read_bytes()
run(setup, ['--silent'], sandbox, accepted=(18,))
check((legacy / '_cyinstall/app-install.json').read_bytes() == before and not canonical.exists(), 'corrected same-version setup leaves an existing installation in place')
_, result = engine(legacy, sandbox, 'check')
check(result and result['status'] == 'up_to_date', 'existing suffixed installation still checks updates with its own engine')
profile = sandbox / 'LocalAppData/CyEngineHub'; profile.mkdir(exist_ok=True)
saved = profile / 'retained-settings.json'; saved.write_text('{"keep":"existing"}')
saved_hash = sha(saved)
engine(legacy, sandbox, 'uninstall', '--clean', '--keep', 'config,data', '--yes')
run(setup, ['--silent', '--set', 'desktop_shortcut=true'], sandbox)
metadata(canonical, sandbox)
check(sha(saved) == saved_hash and not (legacy / '_cyinstall/app-install.json').exists(), 'supported uninstall/reinstall changes the directory and preserves the external profile')
engine(canonical, sandbox, 'uninstall', '--clean', '--keep', 'config,data', '--yes')

portable = work / 'portable/CyEngineHub'
with zipfile.ZipFile(assets / f'CyEngineHub-{version}-win-x64-portable.zip') as archive: archive.extractall(portable)
marker = json.loads((portable / '_cyinstall/app-install.json').read_text(encoding='utf-8-sig'))
check(marker['install_dir'] == '.' and marker['portable'], 'regenerated portable keeps its relative engine receipt')
launch(portable, work / 'portable-sandbox')
moved = work / 'portable moved/CyEngineHub'; moved.parent.mkdir()
shutil.move(portable, moved)
_, result = engine(moved, work / 'portable-sandbox', 'check')
check(result and result['status'] == 'up_to_date' and (moved / 'Data/cyenginehub.db').exists(), 'portable remains autonomous with its data after a folder move')
(args.report / 'result.json').write_text(json.dumps({'passed':len(checks),'checks':checks,'version':version,'work':str(work)},indent=2))
print(f'PASS all {len(checks)} directory packaging checks', flush=True)
