namespace DesktopPet.Core;

public sealed record FrameInfo(string Path,int Width,int Height,bool HasAlpha);
public sealed record ResourceIssue(string Path,string Message);
public sealed record PetResource(string Directory,PetManifest Manifest,IReadOnlyDictionary<string,IReadOnlyList<FrameInfo>> Frames,IReadOnlyList<ResourceIssue> Issues);
public sealed record PetSummary(string Directory,string Id,string Name,int ActionCount,string? ThumbnailPath,bool IsReadOnly=false);
public interface IPetResourceService
{
    Task<IReadOnlyList<PetSummary>> ListAsync(CancellationToken token=default);
    Task<PetResource> LoadAsync(string directory,CancellationToken token=default);
    Task<PetResource> ImportFolderAsync(string folder,CancellationToken token=default);
    Task<PetResource> ImportZipAsync(string zip,CancellationToken token=default);
    Task<PetResource> ImportFramesAsync(IEnumerable<string> files,string name,string action="Idle",CancellationToken token=default);
    Task<PetResource> ReplaceActionAsync(string directory,string action,IEnumerable<string> files,CancellationToken token=default);
    Task<PetResource> SaveAsync(string directory,PetManifest manifest,CancellationToken token=default);
    Task<PetResource> DeleteActionAsync(string directory,string action,CancellationToken token=default);
    Task DeleteAsync(string directory,CancellationToken token=default);
}
public sealed class NaturalFileComparer : IComparer<string>
{
    public static readonly NaturalFileComparer Instance=new();
    public int Compare(string? a,string? b)
    {
        if(a is null)return b is null?0:-1;if(b is null)return 1;int i=0,j=0;
        while(i<a.Length&&j<b.Length)
        {
            if(char.IsAsciiDigit(a[i])&&char.IsAsciiDigit(b[j]))
            {
                int ai=i,bj=j;while(i<a.Length&&char.IsAsciiDigit(a[i]))i++;while(j<b.Length&&char.IsAsciiDigit(b[j]))j++;
                int az=ai,bz=bj;while(az<i-1&&a[az]=='0')az++;while(bz<j-1&&b[bz]=='0')bz++;
                int n=(i-az).CompareTo(j-bz);if(n!=0)return n;
                n=string.Compare(a,az,b,bz,i-az,StringComparison.Ordinal);if(n!=0)return n;
            }
            else{int n=char.ToUpperInvariant(a[i]).CompareTo(char.ToUpperInvariant(b[j]));if(n!=0)return n;i++;j++;}
        }
        var result=(a.Length-i).CompareTo(b.Length-j);return result!=0?result:StringComparer.Ordinal.Compare(a,b);
    }
}
