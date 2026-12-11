using System;
using System.Runtime.InteropServices;

/// <summary>Opens the Windows "Open file" dialog to pick an image (used to hang your own photos).</summary>
public static class FileDialog
{
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    class OpenFileName
    {
        public int structSize = Marshal.SizeOf(typeof(OpenFileName));
        public IntPtr dlgOwner = IntPtr.Zero;
        public IntPtr instance = IntPtr.Zero;
        public string filter;
        public string customFilter;
        public int maxCustFilter;
        public int filterIndex;
        public string file;
        public int maxFile;
        public string fileTitle;
        public int maxFileTitle;
        public string initialDir;
        public string title;
        public int flags;
        public short fileOffset;
        public short fileExtension;
        public string defExt;
        public IntPtr custData = IntPtr.Zero;
        public IntPtr hook = IntPtr.Zero;
        public string templateName;
        public IntPtr reservedPtr = IntPtr.Zero;
        public int reservedInt;
        public int flagsEx;
    }

    [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool GetOpenFileName([In, Out] OpenFileName ofn);
#endif

    /// <summary>Returns the chosen file path, or null if the player cancelled.</summary>
    public static string PickImage()
    {
#if UNITY_EDITOR
        string path = UnityEditor.EditorUtility.OpenFilePanel("Choose a picture", "", "png,jpg,jpeg");
        return string.IsNullOrEmpty(path) ? null : path;
#elif UNITY_STANDALONE_WIN
        var ofn = new OpenFileName
        {
            filter = "Images (*.png;*.jpg;*.jpeg)\0*.png;*.jpg;*.jpeg\0\0",
            file = new string('\0', 1024),
            maxFile = 1024,
            fileTitle = new string('\0', 256),
            maxFileTitle = 256,
            initialDir = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
            title = "Choose a picture for your wall",
            flags = 0x00080000 | 0x00001000 | 0x00000800 | 0x00000008, // explorer, file must exist, path must exist, keep directory
        };
        return GetOpenFileName(ofn) ? ofn.file.TrimEnd('\0') : null;
#else
        return null;
#endif
    }
}
