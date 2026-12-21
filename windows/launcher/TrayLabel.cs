using System;
using System.Runtime.InteropServices;

internal static class TrayLabel {
    // tray_manager assigns the first icon this ID in the packaged Windows runtime.
    const uint IconId=0x04000001;
    const uint NIM_MODIFY=1,NIF_TIP=4;
    delegate bool Visit(IntPtr window,IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumWindows(Visit visit,IntPtr data);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent,IntPtr previous,string cls,string title);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out int pid);
    [DllImport("shell32.dll")] static extern int Shell_NotifyIconGetRect(ref Identifier id,out Bounds bounds);
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)] static extern bool Shell_NotifyIcon(uint action,ref IconData data);
    [StructLayout(LayoutKind.Sequential)] struct Bounds { public int left,top,right,bottom; }
    [StructLayout(LayoutKind.Sequential)] struct Identifier { public int size;public IntPtr window;public uint id;public Guid guid; }
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct IconData {
        public int size;public IntPtr window; public uint id,flags,callback;public IntPtr icon;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string tip;
        public uint state,mask;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=256)]public string info;
        public uint version;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=64)]public string title;
        public uint infoFlags;public Guid guid;public IntPtr balloonIcon;
    }
    static bool Update(IntPtr window,int target){
        int pid;GetWindowThreadProcessId(window,out pid);
        if(pid!=target)return false;
        var id=new Identifier{size=Marshal.SizeOf(typeof(Identifier)),window=window,id=IconId};
        Bounds rect;
        if(Shell_NotifyIconGetRect(ref id,out rect)<0)return false;
        var data=new IconData{size=Marshal.SizeOf(typeof(IconData)),window=window,id=IconId,flags=NIF_TIP,tip="UserGuard VPN"};
        return Shell_NotifyIcon(NIM_MODIFY,ref data);
    }
    internal static bool Apply(int target){
        bool done=false;
        EnumWindows(delegate(IntPtr h,IntPtr unused){done=Update(h,target);return !done;},IntPtr.Zero);
        if(done)return true;
        IntPtr item=IntPtr.Zero;
        while((item=FindWindowEx(new IntPtr(-3),item,null,null))!=IntPtr.Zero)
            if(Update(item,target))return true;
        return false;
    }
}
