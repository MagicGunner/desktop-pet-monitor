using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using DesktopPet.Core;

namespace DesktopPet.Infrastructure;

public interface ISecretVault
{
    string? Read(EmailAccount account,string slot);
    void Write(EmailAccount account,string slot,string? value);
}

// Scope each secret to this data directory, account and endpoint. Editing an IMAP
// hostname in the snapshot must never redirect an existing password.
public sealed class SecretVault(SettingsStore settings) : ISecretVault
{
    string Key(EmailAccount a,string slot) => Convert.ToHexString(SHA256.HashData(
        System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new {root=Path.GetFullPath(settings.Root),a.Id,a.Provider,a.Address,a.Host,a.Port,a.StartTls,a.ClientId,slot})));
    public string? Read(EmailAccount a,string slot)
    {
        var key=Key(a,slot);
        if(OperatingSystem.IsWindows())
        {
            var file=Path.Combine(settings.Root,key+".dpapi");
            if(!File.Exists(file))return null;
            var bytes=ProtectedData.Unprotect(File.ReadAllBytes(file),Encoding.UTF8.GetBytes(key),DataProtectionScope.CurrentUser);
            try{return Encoding.UTF8.GetString(bytes);}finally{CryptographicOperations.ZeroMemory(bytes);}
        }
        if(OperatingSystem.IsMacOS())return Keychain(key,null,false);
        throw new PlatformNotSupportedException();
    }
    public void Write(EmailAccount a,string slot,string? value)
    {
        var key=Key(a,slot);
        if(OperatingSystem.IsWindows())
        {
            var file=Path.Combine(settings.Root,key+".dpapi");
            if(value==null){File.Delete(file);return;}
            var bytes=Encoding.UTF8.GetBytes(value);
            try
            {
                File.WriteAllBytes(file+".tmp",ProtectedData.Protect(bytes,Encoding.UTF8.GetBytes(key),DataProtectionScope.CurrentUser));
                File.Move(file+".tmp",file,true);
            }
            finally{CryptographicOperations.ZeroMemory(bytes);}
        }
        else if(OperatingSystem.IsMacOS())Keychain(key,value,true);
        else throw new PlatformNotSupportedException();
    }

    const string Security="/System/Library/Frameworks/Security.framework/Security";
    [DllImport(Security)] static extern int SecKeychainFindGenericPassword(nint chain,int sl,byte[] service,int kl,byte[] key,out int len,out nint password,out nint item);
    [DllImport(Security)] static extern int SecKeychainAddGenericPassword(nint chain,int sl,byte[] service,int kl,byte[] key,int len,byte[] password,nint item);
    [DllImport(Security)] static extern int SecKeychainItemModifyAttributesAndData(nint item,nint attributes,int length,byte[] bytes);
    [DllImport(Security)] static extern int SecKeychainItemFreeContent(nint attributes,nint data);
    [DllImport(Security)] static extern int SecKeychainItemDelete(nint item);
    [DllImport("/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation")] static extern void CFRelease(nint item);

    static string? Keychain(string id,string? value,bool write)
    {
        var service=Encoding.UTF8.GetBytes("io.desktoppet.monitor");
        var key=Encoding.UTF8.GetBytes(id);
        int rc=SecKeychainFindGenericPassword(0,service.Length,service,key.Length,key,out var size,out var bytes,out var item);
        if(rc!=0 && rc!=-25300)throw new CryptographicException("Keychain inaccessible");
        try
        {
            if(!write)return rc==0?Marshal.PtrToStringUTF8(bytes,size):null;
            if(value==null)
            {
                if(rc==0 && SecKeychainItemDelete(item)!=0)throw new CryptographicException();
                return null;
            }
            var secret=Encoding.UTF8.GetBytes(value);
            try
            {
                int result=rc==0?SecKeychainItemModifyAttributesAndData(item,0,secret.Length,secret):
                    SecKeychainAddGenericPassword(0,service.Length,service,key.Length,key,secret.Length,secret,0);
                if(result!=0)throw new CryptographicException();
            }
            finally{CryptographicOperations.ZeroMemory(secret);}
            return null;
        }
        finally
        {
            if(bytes!=0)SecKeychainItemFreeContent(0,bytes);
            if(item!=0)CFRelease(item);
        }
    }
}
