using System.Runtime.InteropServices;
using BookTranslator.Core.Platform;

namespace BookTranslator.App.Platform;

/// <summary>
/// The Recycle Bin through the Windows shell. <c>FOF_ALLOWUNDO</c> sends the folder to the Recycle Bin;
/// <c>FOF_WANTNUKEWARNING</c> makes Windows ask before it would delete permanently (folder too large for the bin, or
/// a drive without one) instead of doing it silently.
/// </summary>
public sealed class ShellFolderRecycler : IFolderRecycler
{
    private const uint FoDelete = 0x3;
    private const ushort FofSilent = 0x4;
    private const ushort FofNoConfirmation = 0x10;
    private const ushort FofAllowUndo = 0x40;
    private const ushort FofWantNukeWarning = 0x4000;

    public void Recycle(string folder)
    {
        // pFrom is a list of paths, each ended by a null character, and the list by a second one.
        var from = Marshal.StringToHGlobalUni(Path.GetFullPath(folder) + "\0\0");
        try
        {
            var operation = new ShFileOpStruct
            {
                wFunc = FoDelete,
                pFrom = from,
                fFlags = FofAllowUndo | FofNoConfirmation | FofSilent | FofWantNukeWarning,
            };
            var result = SHFileOperation(ref operation);
            if (result != 0)
                throw new IOException($"The Recycle Bin refused the folder (shell error 0x{result:X}).");
            if (operation.fAnyOperationsAborted)
                throw new IOException("Moving the folder to the Recycle Bin was cancelled.");
        }
        finally
        {
            Marshal.FreeHGlobal(from);
        }
    }

    // 64-bit layout (default packing); this app runs as a 64-bit process (x64 or ARM64).
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ShFileOpStruct
    {
        public IntPtr hwnd;
        public uint wFunc;
        public IntPtr pFrom;
        public IntPtr pTo;
        public ushort fFlags;
        [MarshalAs(UnmanagedType.Bool)] public bool fAnyOperationsAborted;
        public IntPtr hNameMappings;
        public IntPtr lpszProgressTitle;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHFileOperation(ref ShFileOpStruct operation);
}
