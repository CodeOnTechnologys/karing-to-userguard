using Accessibility;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;

// The shipped Flutter payload predates the Dart default. Apply the same
// preference through its Windows accessibility interface on the add form only.
internal sealed class NewSubscription {
    const int Text = 41, Edit = 42, CheckBox = 44, Checked = 16;
    [DllImport("user32.dll", CharSet=CharSet.Unicode)]
    static extern IntPtr FindWindowEx(IntPtr parent, IntPtr child, string cls, string title);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out int pid);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
    [DllImport("oleacc.dll")]
    static extern int AccessibleObjectFromWindow(IntPtr h, uint obj, ref Guid id,
        [MarshalAs(UnmanagedType.Interface)] out IAccessible root);
    [DllImport("oleacc.dll")]
    static extern int AccessibleChildren(IAccessible a, int start, int count,
        [Out, MarshalAs(UnmanagedType.LPArray, SizeParamIndex=2)] object[] children, out int got);

    readonly HashSet<string> titles = new HashSet<string>();
    bool handled;
    NewSubscription() {
        using (var reader = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("ProfileTitles"))) {
            string title;
            while ((title = reader.ReadLine()) != null) titles.Add(title);
        }
    }

    // This form's heading precedes the link and remark fields. The profile
    // editor has a different heading. Never read input values or submit forms.
    sealed class Form {
        public bool adding;
        public int fields;
        public IAccessible hwid;
    }
    void Inspect(IAccessible node, int depth, Form form) {
        if (depth > 14 || form.hwid != null || (!form.adding && depth > 5)) return;
        int role = Convert.ToInt32(node.get_accRole(0));
        if (role == Text && depth == 5) {
            form.adding = titles.Contains((node.get_accName(0) ?? "").Trim());
        }
        if (form.adding && role == Edit) form.fields++;
        if (form.adding && form.fields >= 2 && role == CheckBox &&
            (node.get_accName(0) ?? "").Trim() == "X-HWID") {
            form.hwid = node;
            return;
        }
        if ((!form.adding && depth >= 5) || (handled && form.adding)) return;
        int count = Math.Min(node.accChildCount, 80);
        if (count <= 0) return;
        var children = new object[count];
        int got;
        if (AccessibleChildren(node, 0, count, children, out got) < 0) return;
        for (int i=0; i<got; ++i) {
            var child = children[i] as IAccessible;
            if (child != null) Inspect(child, depth+1, form);
            if (form.hwid != null || (form.adding && handled)) break;
        }
    }

    void Check(IntPtr view) {
        Guid id = typeof(IAccessible).GUID;
        IAccessible root;
        if (AccessibleObjectFromWindow(view, unchecked((uint)-4), ref id, out root) != 0 || root == null) return;
        var form = new Form();
        Inspect(root, 0, form);
        if (!form.adding) { handled = false; return; }
        if (handled || form.hwid == null) return;
        int state = Convert.ToInt32(form.hwid.get_accState(0));
        if ((state & 1) != 0) return;
        if ((state & Checked) == 0) form.hwid.accDoDefaultAction(0);
        handled = true;
    }

    public static void Watch(string app, Process started) {
        Dashboard.Start(app);
        using (var mutex = new Mutex(false, @"Local\UserGuardVPNLauncher")) {
            try { if (!mutex.WaitOne(0)) return; } catch (AbandonedMutexException) {}
            try {
                // A previous launcher can still be serving this app during an in-place upgrade.
                Mutex old;
                bool legacy = Mutex.TryOpenExisting(@"Local\UserGuardVPNNewSubscription", out old);
                if (legacy) old.Dispose();
                var helper = new NewSubscription();
                if (started != null) started.WaitForInputIdle(10000);
                for (int i = 0; i < 100; i++) {
                    var window = FindWindowEx(IntPtr.Zero, IntPtr.Zero, "FLUTTER_RUNNER_WIN32_WINDOW", "UserGuard VPN");
                    if (window == IntPtr.Zero) { Thread.Sleep(200); continue; }
                    int pid;
                    GetWindowThreadProcessId(window, out pid);
                    using (var process = Process.GetProcessById(pid)) {
                        if (!String.Equals(process.MainModule.FileName, app, StringComparison.OrdinalIgnoreCase)) return;
                        using (var name = new AboutName(window)) {
                            var nextCheck = DateTime.MinValue;
                            while (!process.HasExited) {
                                System.Windows.Forms.Application.DoEvents();
                                if (!IsWindowVisible(window) || IsIconic(window)) {
                                    name.Hide();
                                    Thread.Sleep(350);
                                    continue;
                                }
                                var view = FindWindowEx(window, IntPtr.Zero, "FLUTTERVIEW", null);
                                try {
                                    name.RefreshName(view);
                                    if (!legacy && view != IntPtr.Zero && DateTime.UtcNow >= nextCheck) {
                                        helper.Check(view);
                                        nextCheck = DateTime.UtcNow.AddMilliseconds(350);
                                    }
                                } catch (COMException) { name.Hide(); }
                                  catch (ArgumentException) { name.Hide(); }
                                Thread.Sleep(name.Visible ? 55 : 200);
                            }
                        }
                    }
                    return;
                }
            } finally { mutex.ReleaseMutex(); }
        }
    }
}
