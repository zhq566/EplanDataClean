using System;
using System.IO;
using System.Runtime.InteropServices;

namespace EplanCleanner
{
    // The shell normally permits a permanent-delete fallback. Veto any non-recycle
    // transfer in PreDeleteItem and require a returned recycle item before success.
    internal static class RecycleBin
    {
        [ComImport, Guid("947AAB5F-0A5C-4C13-B4D6-4BF7836FC9F8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IFileOperation {
            void Advise(IntPtr sink,out uint cookie);void Unadvise(uint cookie);void SetOperationFlags(uint flags);
            void SetProgressMessage(IntPtr text);void SetProgressDialog(IntPtr dialog);void SetProperties(IntPtr props);void SetOwnerWindow(IntPtr hwnd);
            void ApplyPropertiesToItem(IntPtr item);void ApplyPropertiesToItems(IntPtr items);void RenameItem(IntPtr item,IntPtr name,IntPtr sink);void RenameItems(IntPtr items,IntPtr name);
            void MoveItem(IntPtr item,IntPtr dest,IntPtr name,IntPtr sink);void MoveItems(IntPtr items,IntPtr dest);void CopyItem(IntPtr item,IntPtr dest,IntPtr name,IntPtr sink);void CopyItems(IntPtr items,IntPtr dest);
            void DeleteItem(IntPtr item,[MarshalAs(UnmanagedType.Interface)] ISink sink);void DeleteItems(IntPtr items);void NewItem(IntPtr dest,uint attr,IntPtr name,IntPtr template,IntPtr sink);void PerformOperations();void GetAnyOperationsAborted([MarshalAs(UnmanagedType.Bool)]out bool aborted);
        }
        [ComVisible(true),Guid("04B0F1A7-9490-44BC-96E1-4296A31252E2"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface ISink {
            [PreserveSig]int StartOperations();[PreserveSig]int FinishOperations(int hr);
            [PreserveSig]int PreRenameItem(uint f,IntPtr i,IntPtr n);[PreserveSig]int PostRenameItem(uint f,IntPtr i,IntPtr n,int hr,IntPtr r);
            [PreserveSig]int PreMoveItem(uint f,IntPtr i,IntPtr d,IntPtr n);[PreserveSig]int PostMoveItem(uint f,IntPtr i,IntPtr d,IntPtr n,int hr,IntPtr r);
            [PreserveSig]int PreCopyItem(uint f,IntPtr i,IntPtr d,IntPtr n);[PreserveSig]int PostCopyItem(uint f,IntPtr i,IntPtr d,IntPtr n,int hr,IntPtr r);
            [PreserveSig]int PreDeleteItem(uint f,IntPtr i);[PreserveSig]int PostDeleteItem(uint f,IntPtr i,int hr,IntPtr r);
            [PreserveSig]int PreNewItem(uint f,IntPtr d,IntPtr n);[PreserveSig]int PostNewItem(uint f,IntPtr d,IntPtr n,IntPtr t,uint a,int hr,IntPtr r);
            [PreserveSig]int UpdateProgress(uint t,uint done);[PreserveSig]int ResetTimer();[PreserveSig]int PauseTimer();[PreserveSig]int ResumeTimer();
        }
        [ComVisible(true),ClassInterface(ClassInterfaceType.None)] public sealed class Sink:ISink {
            internal bool Recycled;
            public int PreDeleteItem(uint f,IntPtr i){return (f&0x80)!=0?0:unchecked((int)0x80004004);}
            public int PostDeleteItem(uint f,IntPtr i,int hr,IntPtr r){Recycled=hr>=0 && r!=IntPtr.Zero;return 0;}
            public int StartOperations()=>0;public int FinishOperations(int hr)=>0; public int PreRenameItem(uint f,IntPtr i,IntPtr n)=>0;public int PostRenameItem(uint f,IntPtr i,IntPtr n,int hr,IntPtr r)=>0;
            public int PreMoveItem(uint f,IntPtr i,IntPtr d,IntPtr n)=>0;public int PostMoveItem(uint f,IntPtr i,IntPtr d,IntPtr n,int hr,IntPtr r)=>0;public int PreCopyItem(uint f,IntPtr i,IntPtr d,IntPtr n)=>0;public int PostCopyItem(uint f,IntPtr i,IntPtr d,IntPtr n,int hr,IntPtr r)=>0;
            public int PreNewItem(uint f,IntPtr d,IntPtr n)=>0;public int PostNewItem(uint f,IntPtr d,IntPtr n,IntPtr t,uint a,int hr,IntPtr r)=>0;public int UpdateProgress(uint t,uint done)=>0;public int ResetTimer()=>0;public int PauseTimer()=>0;public int ResumeTimer()=>0;
        }
        [DllImport("shell32.dll",CharSet=CharSet.Unicode,PreserveSig=false)] static extern void SHCreateItemFromParsingName(string name,IntPtr context,ref Guid iid,out IntPtr item);
        internal static void Send(ResourceItem item)
        {
            FilesProcess.Validate(item);
            if(new DriveInfo(Path.GetPathRoot(item.Path)).DriveType!=DriveType.Fixed)throw new IOException("仅允许本机固定磁盘使用回收站。");
            var op=(IFileOperation)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("3AD05575-8857-4850-9277-11B85BDB8E09")));IntPtr shell=IntPtr.Zero;
            try {var iid=new Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE");SHCreateItemFromParsingName(item.Path,IntPtr.Zero,ref iid,out shell);var sink=new Sink();op.SetOperationFlags(0x00080000|0x00100000|0x0040|0x0010|0x0400|0x0004);op.DeleteItem(shell,sink);op.PerformOperations();bool aborted;op.GetAnyOperationsAborted(out aborted);if(aborted || !sink.Recycled)throw new IOException("Windows 未确认移入回收站。不会重试永久删除。");}
            finally{if(shell!=IntPtr.Zero)Marshal.Release(shell);Marshal.FinalReleaseComObject(op);}
        }
    }
}
