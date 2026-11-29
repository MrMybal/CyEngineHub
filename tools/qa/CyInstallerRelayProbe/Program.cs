using System.Diagnostics;
using System.Globalization;

var root = Path.GetFullPath(args[0]);
var ready = Path.Combine(root, "ready");
var release = Path.Combine(root, "release");
if (args.Length == 2 && args[1] == "--child")
{
    File.WriteAllText(ready, Environment.ProcessId.ToString(CultureInfo.InvariantCulture));
    for (var i = 0; i < 1500 && !File.Exists(release); i++) await Task.Delay(20);
    return File.Exists(release) ? 7 : 8;
}
var target = Path.Combine(root, "relay");
Directory.CreateDirectory(target);
foreach (var suffix in new[] { ".exe", ".dll", ".deps.json", ".runtimeconfig.json" })
    File.Copy(Path.Combine(AppContext.BaseDirectory, "cyinstall-ui" + suffix), Path.Combine(target, "cyinstall-ui" + suffix));
using var child = Process.Start(new ProcessStartInfo(Path.Combine(target, "cyinstall-ui.exe"))
{
    UseShellExecute = false, CreateNoWindow = true, ArgumentList = { root, "--child" }
})!;
for (var i = 0; i < 500 && !File.Exists(ready); i++) await Task.Delay(10);
return File.Exists(ready) ? 0 : 9;
