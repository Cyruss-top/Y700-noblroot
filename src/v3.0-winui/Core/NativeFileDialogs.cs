using System.Runtime.InteropServices;

namespace Y700FlashTool;

/// <summary>
/// Win32 COM 文件/文件夹选择对话框。
/// 在 requireAdministrator 提权模式下，WinRT FileOpenPicker / FolderPicker 会抛出异常，因此统一使用原生 COM IFileOpenDialog。
/// </summary>
internal static class NativeFileDialogs
{
    private const uint FOS_PICKFOLDERS = 0x00000020;
    private const uint FOS_FORCEFILESYSTEM = 0x00000040;
    private const uint FOS_FILEMUSTEXIST = 0x00001000;
    private const uint FOS_PATHMUSTEXIST = 0x00000800;
    private const uint SIGDN_FILESYSPATH = 0x80058000;
    private const int ERROR_CANCELLED = unchecked((int)0x800704C7);

    public static string? PickFile(IntPtr ownerHwnd, string title, string filterName, string filterSpec)
    {
        return ShowOpenDialog(ownerHwnd, title, pickFolder: false, filterName, filterSpec);
    }

    public static string? PickFolder(IntPtr ownerHwnd, string title)
    {
        return ShowOpenDialog(ownerHwnd, title, pickFolder: true, null, null);
    }

    private static string? ShowOpenDialog(
        IntPtr ownerHwnd,
        string title,
        bool pickFolder,
        string? filterName,
        string? filterSpec)
    {
        IFileOpenDialog? dialog = null;
        IShellItem? resultItem = null;
        try
        {
            dialog = (IFileOpenDialog)new FileOpenDialogClass();
            dialog.GetOptions(out uint options);
            options |= FOS_FORCEFILESYSTEM | FOS_PATHMUSTEXIST;
            if (pickFolder)
            {
                options |= FOS_PICKFOLDERS;
            }
            else
            {
                options |= FOS_FILEMUSTEXIST;
            }
            dialog.SetOptions(options);
            dialog.SetTitle(title);

            if (!pickFolder && !string.IsNullOrEmpty(filterName) && !string.IsNullOrEmpty(filterSpec))
            {
                COMDLG_FILTERSPEC[] specs =
                {
                    new COMDLG_FILTERSPEC { pszName = filterName, pszSpec = filterSpec },
                    new COMDLG_FILTERSPEC { pszName = "所有文件 (*.*)", pszSpec = "*.*" }
                };
                dialog.SetFileTypes((uint)specs.Length, specs);
            }

            int hr = dialog.Show(ownerHwnd);
            if (hr == ERROR_CANCELLED)
            {
                return null;
            }
            if (hr < 0)
            {
                Marshal.ThrowExceptionForHR(hr);
            }

            dialog.GetResult(out resultItem);
            if (resultItem == null) return null;

            resultItem.GetDisplayName(SIGDN_FILESYSPATH, out IntPtr pszString);
            if (pszString == IntPtr.Zero) return null;
            try
            {
                return Marshal.PtrToStringUni(pszString);
            }
            finally
            {
                Marshal.FreeCoTaskMem(pszString);
            }
        }
        finally
        {
            if (resultItem != null) Marshal.FinalReleaseComObject(resultItem);
            if (dialog != null) Marshal.FinalReleaseComObject(dialog);
        }
    }

    [ComImport]
    [Guid("DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7")]
    [ClassInterface(ClassInterfaceType.None)]
    private class FileOpenDialogClass
    {
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct COMDLG_FILTERSPEC
    {
        public string pszName;
        public string pszSpec;
    }

    [ComImport]
    [Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItem
    {
        void BindToHandler(IntPtr pbc, [MarshalAs(UnmanagedType.LPStruct)] Guid bhid, [MarshalAs(UnmanagedType.LPStruct)] Guid riid, out IntPtr ppv);
        void GetParent(out IShellItem ppsi);
        void GetDisplayName(uint sigdnName, out IntPtr ppszName);
        void GetAttributes(uint sfgaoMask, out uint psfgaoAttribs);
        void Compare(IShellItem psi, uint hint, out int piOrder);
    }

    [ComImport]
    [Guid("d57c7288-d4ad-4768-be02-9d969532d960")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IFileOpenDialog
    {
        [PreserveSig]
        int Show(IntPtr hwndOwner);
        void SetFileTypes(uint cFileTypes, [MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 0)] COMDLG_FILTERSPEC[] rgFilterSpec);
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
        void SetClientGuid([MarshalAs(UnmanagedType.LPStruct)] Guid guid);
        void ClearClientData();
        void SetFilter(IntPtr pFilter);
        void GetResults(out IntPtr ppenum);
        void GetSelectedItems(out IntPtr ppsai);
    }
}
