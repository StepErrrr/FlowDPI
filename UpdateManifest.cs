namespace Flow;

static class UpdateManifest
{
    internal static readonly Version Current=new(1,0,0);
    // Supplied by the maintainer at build time. Never trust a key delivered by the feed.
    internal static string? Pin=>System.Reflection.CustomAttributeExtensions
        .GetCustomAttributes<System.Reflection.AssemblyMetadataAttribute>(typeof(UpdateManifest).Assembly)
        .SingleOrDefault(a=>a.Key=="UpdatePublicKey")?.Value;

    internal static (Uri Asset,string Digest) Verify(byte[] manifest,byte[] signature,string key,Version version){
        if(manifest.Length is 0 or >16384||version<=Current||version.Revision!=-1||version.Build<0)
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
}
