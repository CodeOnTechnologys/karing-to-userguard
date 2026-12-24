using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
[assembly: AssemblyTitle("UserGuard VPN Launcher")]
[assembly: AssemblyProduct("UserGuard VPN")]
[assembly: AssemblyVersion("0.0.2.0")]
[assembly: AssemblyFileVersion("0.0.02")]
[assembly: AssemblyInformationalVersion("0.0.02")]
[assembly: AssemblyDescription("Opens the local UserGuard VPN build")]
internal static class Launcher {
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr window, int command);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr FindWindow(string className, string title);
    // The compiled app reads these eight optional links at startup. Keep
    // the server's refresh schedule and all unrelated settings unchanged.
    internal static void ConfigureLinks(string path,string notice) {
        bool existing=File.Exists(path);
        var json = new JavaScriptSerializer();
        var config = existing ? json.Deserialize<Dictionary<string,object>>(File.ReadAllText(path)) : new Dictionary<string,object>();
        if (config == null) return;
        bool changed = false;
        if(File.Exists(notice)){
            string localUrl=new Uri(Path.GetFullPath(notice)).AbsoluteUri;
            object current;
            if(!config.TryGetValue("privacy_policy",out current) || !String.Equals(current,localUrl)){
                config["privacy_policy"]=localUrl;
                changed=true;
            }
        }
        if(!existing){
            if(!changed)return;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            config["latest_check"]=DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss",System.Globalization.CultureInfo.InvariantCulture);
        }
        foreach (string key in new [] { "get_tranffic", "tutorial", "faq", "rulesets", "htmltools", "download", "follow", "telegram" }) {
            object value;
            if (!config.TryGetValue(key, out value) || !String.Equals(value, "")) {
                config[key] = "";
                changed = true;
            }
        }
        if (!changed) return;
        string tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try {
            File.WriteAllText(tmp, json.Serialize(config));
            string backup = path + ".before-link-removal";
            if(existing)File.Replace(tmp, path, File.Exists(backup) ? null : backup);
            else File.Move(tmp,path);
        } finally {
            if (File.Exists(tmp)) File.Delete(tmp);
        }
    }

    [STAThread]
    static void Main() {
        try {
            string app = Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                @"UserGuard VPN\karing.exe");
            if (!File.Exists(app))
                throw new FileNotFoundException("The UserGuard VPN runtime is missing. Keep the UserGuard VPN folder beside this launcher.");
            IntPtr existing = FindWindow("FLUTTER_RUNNER_WIN32_WINDOW", "UserGuard VPN");
            if (existing != IntPtr.Zero) {
                ShowWindowAsync(existing, IsIconic(existing) ? 9 : 5);
                SetForegroundWindow(existing);
                NewSubscription.Watch(app, null);
                return;
            }
            foreach (Process p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(app))) {
                using (p) {
                    IntPtr window = p.MainWindowHandle;
                    if (window == IntPtr.Zero) continue;
                    if (p.MainWindowTitle != "UserGuard VPN") {
                        MessageBox.Show("Exit Karing from its system tray menu before opening UserGuard VPN.", "UserGuard VPN");
                        return;
                    }
                    ShowWindowAsync(window, IsIconic(window) ? 9 : 5);
                    SetForegroundWindow(window);
                    NewSubscription.Watch(app, null);
                    return;
                }
            }
            try {
                ConfigureLinks(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    @"UserGuard\UserGuard VPN\remote_config.json"),Path.Combine(Path.GetDirectoryName(app),@"data\privacy.html"));
            } catch (Exception e) {
                MessageBox.Show("Could not configure the privacy notice and app links. " + e.Message, "UserGuard VPN");
            }
            Process started = Process.Start(new ProcessStartInfo(app) {
                UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(app)
            });
            NewSubscription.Watch(app, started);
        } catch (Exception error) {
            MessageBox.Show(error.Message, "UserGuard VPN", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
