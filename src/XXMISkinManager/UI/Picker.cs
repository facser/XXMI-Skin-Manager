using System.Runtime.InteropServices;

namespace XXMISkinManager.UI;

public static class Picker
{
    public static IntPtr Owner { get; set; }

    public static string? File(string title, params (string Name, string Spec)[] filters) =>
        Show(title, false, false, filters).FirstOrDefault();

    public static List<string> Files(string title, params (string Name, string Spec)[] filters) =>
        Show(title, false, true, filters);

    public static string? Folder(string title, string? initial = null) =>
        Show(title, true, false, [], initial).FirstOrDefault();

    public static readonly (string, string) Images = ("圖片", "*.png;*.jpg;*.jpeg;*.webp;*.gif;*.bmp;*.svg");
    public static readonly (string, string) Archives = ("壓縮檔", "*.zip;*.rar;*.7z");
    public static readonly (string, string) Exe = ("程式", "*.exe;*.bat;*.cmd;*.lnk");
    public static readonly (string, string) Json = ("JSON", "*.json");
    public static readonly (string, string) Ini = ("ini 檔", "*.ini");
    public static readonly (string, string) All = ("所有檔案", "*.*");

    private const uint FOS_NOCHANGEDIR = 0x8, FOS_PICKFOLDERS = 0x20, FOS_FORCEFILESYSTEM = 0x40,
        FOS_ALLOWMULTISELECT = 0x200, FOS_PATHMUSTEXIST = 0x800, FOS_FILEMUSTEXIST = 0x1000;

    private const uint SIGDN_FILESYSPATH = 0x80058000;
    private const int ERROR_CANCELLED_HR = unchecked((int)0x800704C7);

    private static List<string> Show(string title, bool folders, bool multi, (string Name, string Spec)[] filters, string? initial = null)
    {
        var res = new List<string>();
        IFileOpenDialog? dlg = null;
        try
        {
            dlg = (IFileOpenDialog)new FileOpenDialogRcw();
            dlg.GetOptions(out var opt);
            opt |= FOS_NOCHANGEDIR | FOS_FORCEFILESYSTEM | FOS_PATHMUSTEXIST;
            if (folders) opt |= FOS_PICKFOLDERS;
            else opt |= FOS_FILEMUSTEXIST;
            if (multi) opt |= FOS_ALLOWMULTISELECT;
            dlg.SetOptions(opt);
            dlg.SetTitle(title);
            if (!folders && filters.Length > 0)
            {
                var specs = filters.Select(f => new COMDLG_FILTERSPEC { pszName = f.Name, pszSpec = f.Spec }).ToArray();
                dlg.SetFileTypes((uint)specs.Length, specs);
                dlg.SetFileTypeIndex(1);
            }
            if (!string.IsNullOrWhiteSpace(initial) && Directory.Exists(initial))
            {
                var iid = typeof(IShellItem).GUID;
                if (SHCreateItemFromParsingName(initial, IntPtr.Zero, ref iid, out var item) == 0) dlg.SetFolder(item);
            }
            var hr = dlg.Show(Owner);
            if (hr == ERROR_CANCELLED_HR) return res;
            if (hr != 0) Marshal.ThrowExceptionForHR(hr);
            if (multi)
            {
                dlg.GetResults(out var arr);
                arr.GetCount(out var n);
                for (uint i = 0; i < n; i++)
                {
                    arr.GetItemAt(i, out var it);
                    var p = PathOf(it);
                    if (p != null) res.Add(p);
                }
            }
            else
            {
                dlg.GetResult(out var it);
                var p = PathOf(it);
                if (p != null) res.Add(p);
            }
        }
        catch (Exception e)
        {
            Core.Log.Error(e, "開啟選擇視窗失敗");
        }
        finally
        {
            if (dlg != null) Marshal.ReleaseComObject(dlg);
        }
        return res;
    }

    private static string? PathOf(IShellItem item)
    {
        item.GetDisplayName(SIGDN_FILESYSPATH, out var ptr);
        if (ptr == IntPtr.Zero) return null;
        try { return Marshal.PtrToStringUni(ptr); }
        finally { Marshal.FreeCoTaskMem(ptr); }
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = true)]
    private static extern int SHCreateItemFromParsingName(string pszPath, IntPtr pbc, ref Guid riid, out IShellItem ppv);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct COMDLG_FILTERSPEC
    {
        [MarshalAs(UnmanagedType.LPWStr)] public string pszName;
        [MarshalAs(UnmanagedType.LPWStr)] public string pszSpec;
    }

    [ComImport, Guid("DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7")]
    private class FileOpenDialogRcw { }

    [ComImport, Guid("d57c7288-d4ad-4768-be02-9d969532d960"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IFileOpenDialog
    {
        [PreserveSig] int Show(IntPtr parent);
        void SetFileTypes(uint cFileTypes, [MarshalAs(UnmanagedType.LPArray)] COMDLG_FILTERSPEC[] rgFilterSpec);
        void SetFileTypeIndex(uint iFileType);
        void GetFileTypeIndex(out uint piFileType);
        void Advise(IntPtr pfde, out uint pdwCookie);
        void Unadvise(uint dwCookie);
        void SetOptions(uint fos);
        void GetOptions(out uint pfos);
        void SetDefaultFolder(IShellItem psi);
        void SetFolder(IShellItem psi);
        void GetFolder(out IShellItem ppsi);
        void GetCurrentSelection(out IShellItem ppsi);
        void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string pszName);
        void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string pszName);
        void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string pszTitle);
        void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string pszText);
        void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string pszLabel);
        void GetResult(out IShellItem ppsi);
        void AddPlace(IShellItem psi, int fdap);
        void SetDefaultExtension([MarshalAs(UnmanagedType.LPWStr)] string pszDefaultExtension);
        void Close(int hr);
        void SetClientGuid(ref Guid guid);
        void ClearClientData();
        void SetFilter(IntPtr pFilter);
        void GetResults(out IShellItemArray ppenum);
        void GetSelectedItems(out IShellItemArray ppsai);
    }

    [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItem
    {
        void BindToHandler(IntPtr pbc, ref Guid bhid, ref Guid riid, out IntPtr ppv);
        void GetParent(out IShellItem ppsi);
        void GetDisplayName(uint sigdnName, out IntPtr ppszName);
        void GetAttributes(uint sfgaoMask, out uint psfgaoAttribs);
        void Compare(IShellItem psi, uint hint, out int piOrder);
    }

    [ComImport, Guid("b63ea76d-1f85-456f-a19c-48159efa858b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItemArray
    {
        void BindToHandler(IntPtr pbc, ref Guid bhid, ref Guid riid, out IntPtr ppvOut);
        void GetPropertyStore(int flags, ref Guid riid, out IntPtr ppv);
        void GetPropertyDescriptionList(IntPtr keyType, ref Guid riid, out IntPtr ppv);
        void GetAttributes(int attribFlags, uint sfgaoMask, out uint psfgaoAttribs);
        void GetCount(out uint pdwNumItems);
        void GetItemAt(uint dwIndex, out IShellItem ppsi);
        void EnumItems(out IntPtr ppenumShellItems);
    }
}
