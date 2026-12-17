using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security;

namespace AntigravityManager;

internal static class CredentialStore
{
    private const int CredTypeGeneric = 1;
    private const uint PersistLocalMachine = 2;
    private const int ErrorNotFound = 1168;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct Credential
    {
        public uint Flags;
        public uint Type;
        public IntPtr TargetName;
        public IntPtr Comment;
        public System.Runtime.InteropServices.ComTypes.FILETIME LastWritten;
        public uint CredentialBlobSize;
        public IntPtr CredentialBlob;
        public uint Persist;
        public uint AttributeCount;
        public IntPtr Attributes;
        public IntPtr TargetAlias;
        public IntPtr UserName;
    }

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CredWriteW(ref Credential credential, uint flags);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CredReadW(string target, uint type, uint flags, out IntPtr credential);

    [DllImport("advapi32.dll")]
    private static extern void CredFree(IntPtr buffer);

    public static string Target(string userName) => $"AntigravityManager/{userName}";

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CredDeleteW(string target, uint type, uint flags);

    public static void Delete(string userName)
    {
        if (CredDeleteW(Target(userName), CredTypeGeneric, 0)) return;
        int error = Marshal.GetLastWin32Error();
        if (error != ErrorNotFound) throw new Win32Exception(error);
    }

    public static void Save(string userName, SecureString password)
    {
        if (password.Length == 0)
            throw new ArgumentException("请输入本地 Windows 用户的密码。");

        IntPtr targetPointer = Marshal.StringToHGlobalUni(Target(userName));
        IntPtr userPointer = IntPtr.Zero;
        IntPtr blobPointer = IntPtr.Zero;
        try
        {
            userPointer = Marshal.StringToHGlobalUni(userName);
            blobPointer = Marshal.SecureStringToGlobalAllocUnicode(password);
            Credential credential = new()
            {
                Type = CredTypeGeneric,
                TargetName = targetPointer,
                UserName = userPointer,
                CredentialBlobSize = checked((uint)password.Length * sizeof(char)),
                CredentialBlob = blobPointer,
                Persist = PersistLocalMachine
            };
            if (!CredWriteW(ref credential, 0))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error());
            }
        }
        finally
        {
            if (blobPointer != IntPtr.Zero)
                Marshal.ZeroFreeGlobalAllocUnicode(blobPointer);
            Marshal.FreeHGlobal(userPointer);
            Marshal.FreeHGlobal(targetPointer);
        }
    }

    private static IntPtr Open(string userName)
    {
        if (CredReadW(Target(userName), CredTypeGeneric, 0, out IntPtr pointer))
            return pointer;
        int error = Marshal.GetLastWin32Error();
        return error == ErrorNotFound ? IntPtr.Zero : throw new Win32Exception(error);
    }

    public static bool Exists(string userName)
    {
        IntPtr pointer = Open(userName);
        if (pointer == IntPtr.Zero)
            return false;
        try
        {
            return Marshal.PtrToStructure<Credential>(pointer).CredentialBlobSize > 0;
        }
        finally
        {
            CredFree(pointer);
        }
    }

    public static SecureString? Read(string userName)
    {
        IntPtr pointer = Open(userName);
        if (pointer == IntPtr.Zero)
            return null;
        try
        {
            Credential credential = Marshal.PtrToStructure<Credential>(pointer);
            if (credential.CredentialBlob == IntPtr.Zero || credential.CredentialBlobSize == 0 ||
                credential.CredentialBlobSize % sizeof(char) != 0)
                throw new InvalidOperationException("保存的凭据无效，请重新设置额外实例凭据。");
            SecureString password = new();
            try
            {
                for (int offset = 0; offset < credential.CredentialBlobSize; offset += sizeof(char))
                    password.AppendChar((char)Marshal.ReadInt16(credential.CredentialBlob, offset));
                password.MakeReadOnly();
                return password;
            }
            catch
            {
                password.Dispose();
                throw;
            }
        }
        finally
        {
            CredFree(pointer);
        }
    }
}
