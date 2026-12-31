namespace Flow;

static class UpdateManifest
{
    internal static readonly Version Current=Version.Parse(Display.Split('-')[0]);
    internal static string Display=>typeof(UpdateManifest).Assembly
        .GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute),false)
        .Cast<System.Reflection.AssemblyInformationalVersionAttribute>().Single().InformationalVersion.Split('+')[0];
    internal static bool Newer(Version v)=>v>Current||v==Current&&Display.Contains('-');
    internal static bool AboveInstalled(Version candidate,string? registered){
        if(!Newer(candidate))return false;
        if(registered==null)return true;
        return Version.TryParse(registered,out var installed)&&installed.Revision>=0&&
            new Version(candidate.Major,candidate.Minor,candidate.Build,65535)>installed;
    }
    internal static string[] Pins(){
        var assembly=typeof(UpdateManifest).Assembly;
        return assembly.GetManifestResourceNames().Where(n=>n.StartsWith("FlowDPI.UpdateKeys.",StringComparison.Ordinal)
            &&n.EndsWith(".spki",StringComparison.Ordinal)).Select(n=>{
                using var input=assembly.GetManifestResourceStream(n)!;
                using var data=new MemoryStream();input.CopyTo(data);
                return Convert.ToBase64String(data.ToArray());
            }).ToArray();
    }
    internal static (Uri Asset,string Digest) Verify(byte[] manifest,byte[] signature,string key,Version version){
        if(manifest.Length is 0 or >16384||!Newer(version)||version.Revision!=-1||version.Build<0)
            throw new InvalidDataException();
        using var rsa=RSA.Create();
        var spki=Convert.FromBase64String(key);
        rsa.ImportSubjectPublicKeyInfo(spki,out int used);
        if(used!=spki.Length||rsa.KeySize<3072||
            !rsa.VerifyData(manifest,signature,HashAlgorithmName.SHA256,RSASignaturePadding.Pss))
            throw new InvalidDataException();
        using var json=JsonDocument.Parse(manifest,new JsonDocumentOptions{AllowDuplicateProperties=false});
        var root=json.RootElement;
        string file=$"FlowDPI-{version}-x64.exe";
        if(root.GetProperty("schema").GetInt32()!=1||root.GetProperty("version").GetString()!=version.ToString()||
            root.GetProperty("channel").GetString()!="stable"||root.GetProperty("platform").GetString()!="win-x64"||
            root.GetProperty("installer").GetString()!=file)throw new InvalidDataException();
        var digest="sha256:"+root.GetProperty("sha256").GetString();
        string url=$"https://github.com/StepErrrr/FlowDPI/releases/download/v{version}/{file}";
        if(!Audit.ValidRelease(url,digest))throw new InvalidDataException();
        return (new Uri(url),digest);
    }

    internal sealed record Offer(Version Version, Uri Url,string Hash,string Notes,DateTimeOffset Expires);
    internal static Offer Authenticate(byte[] manifest,byte[] sig,string[] pins,Version v){
        foreach(var key in pins){
            (Uri Asset,string Digest) item;
            try{item=Verify(manifest,sig,key,v);}
            catch(InvalidDataException){continue;}
            using var json=JsonDocument.Parse(manifest,new JsonDocumentOptions{AllowDuplicateProperties=false});
            var expires=json.RootElement.GetProperty("expiresUtc").GetDateTimeOffset();
            var notes=json.RootElement.GetProperty("changelog").GetString();
            if(expires<=DateTimeOffset.UtcNow||expires>DateTimeOffset.UtcNow.AddDays(31)||
                string.IsNullOrWhiteSpace(notes)||notes.Length>8192)throw new InvalidDataException();
            return new(v,item.Asset,item.Digest,notes,expires);
        }
        throw new InvalidDataException();
    }

    internal static async Task Stage(Stream input,long? length,string target,string digest,IProgress<int> progress,CancellationToken cancel){
        const int limit=150_000_000;
        if(length is <=0 or >limit)throw new InvalidDataException();
        var part=target+"."+Guid.NewGuid().ToString("N")+".part";
        try{
            await using(var output=new FileStream(part,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536,true)){
                using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                var buffer=new byte[65536];long total=0;int last=-1;
                while(true){
                    int n=await input.ReadAsync(buffer,cancel);
                    if(n==0)break;
                    total+=n;if(total>limit)throw new InvalidDataException();
                    hash.AppendData(buffer,0,n);
                    await output.WriteAsync(buffer.AsMemory(0,n),cancel);
                    int pct=length is long len?(int)Math.Min(99,total*100/len):-1;
                    if(last!=pct){last=pct;progress.Report(pct);}
                }
                if(total==0||length!=null&&length!=total||"sha256:"+Convert.ToHexStringLower(hash.GetHashAndReset())!=digest)
                    throw new InvalidDataException();
            }
            cancel.ThrowIfCancellationRequested();
            File.Move(part,target,false);
            progress.Report(100);
        }finally{if(File.Exists(part))File.Delete(part);}
    }

#if FLOW_TESTS
    internal static async Task SaveVerified(string target,byte[] bytes,string? digest)
    {
        if("sha256:"+Convert.ToHexStringLower(SHA256.HashData(bytes))!=digest)
            throw new InvalidDataException();
        string part=target+"."+Guid.NewGuid().ToString("N")+".part";
        var output=new FileStream(part,FileMode.CreateNew,FileAccess.Write,FileShare.None);
        try{
            await using(output)await output.WriteAsync(bytes);
            File.Move(part,target,false);
        }catch{
            File.Delete(part);
            throw;
        }
    }
#endif
}
