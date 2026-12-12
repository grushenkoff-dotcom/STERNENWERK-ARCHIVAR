using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
namespace Archivar;

public record ImportItem(string Path,string Kind,long? Bytes,string Reason,Attachment? File=null);
public static class Import {
    static readonly HashSet<string> Ext=new(("txt md csv json xml cs cpp c cc h hpp py js jsx ts tsx html htm css yaml yml sql glsl hlsl vert frag toml ini rs go java kt swift sh ps1 bat cmake xaml csproj fs vb tex log pdf docx props targets manifest cmd sln config editorconfig").Split(),StringComparer.OrdinalIgnoreCase);
    static readonly Regex Denied=new(@"(^\.|^bin$|^obj$|^dist$|^publish$|^node_modules$|secret|credential|password|token|private.?key|^id_(rsa|ed25519)|^appsettings|\.pem\b|\.pfx\b|\.key\b)",RegexOptions.IgnoreCase);
    static readonly Regex KnownKey=new(@"-----BEGIN (?:RSA |EC |OPENSSH |ENCRYPTED |DSA )?PRIVATE KEY-----|\bBearer\s+[A-Za-z0-9._~-]{16,}|(?:ghp_|github_pat_|sk-live-|sk-proj-|AKIA)[A-Za-z0-9_-]{10,}",RegexOptions.IgnoreCase);
    static readonly Regex Assignment=new("""(?im)(?:^\s*(?:(?:export|private|public|static|const|readonly|string|var|let)\s+)*|[,{]\s*)(?<quote>["']?)(?:api[_-]?key|password|client[_-]?secret|access[_-]?token)\k<quote>\s*[:=]\s*(?:"(?<value>[^"\r\n]+)"|'(?<value>[^'\r\n]+)'|(?<value>[^\s,;}]+))""");
    static bool Sensitive(string data){
        if(KnownKey.IsMatch(data))return true;
        foreach(Match m in Assignment.Matches(data)){
            var v=m.Groups["value"].Value;
            if(v is "test" or "dummy" or "null" || v.StartsWith("$" )||v.StartsWith("Environment.GetEnvironmentVariable(")||v.StartsWith("Vault.Read("))continue;
            return true;
        }
        return false;
    }
    public static string Redact(string text){
        text=Regex.Replace(text,@"-----BEGIN (?<kind>(?:RSA |EC |OPENSSH |ENCRYPTED |DSA )?PRIVATE KEY)-----[\s\S]*?-----END \k<kind>-----","[redacted]");
        text=KnownKey.Replace(text,"[redacted]");
        return Assignment.Replace(text,m=>{
            var v=m.Groups["value"];var offset=v.Index-m.Index;
            return m.Value[..offset]+"[redacted]"+m.Value[(offset+v.Length)..];
        });
    }
    const int Cap=24*1024*1024;
    public static List<Attachment> Read(IEnumerable<string> paths,List<string> skipped,List<ImportItem>? report=null) {
        var result=new List<Attachment>(); long size=0;
        void Walk(string p,string rel) {
            long? length=null;string kind=Path.GetExtension(rel).TrimStart('.');
            void Skip(string reason){skipped.Add(rel);report?.Add(new(rel,kind,length,reason));}
            try {
            if(p.Split(new[]{Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar},StringSplitOptions.RemoveEmptyEntries).Any(n=>n!=".editorconfig"&&Denied.IsMatch(n))){if(File.Exists(p))length=new FileInfo(p).Length;Skip("Excluded path");return;}
                var attr=File.GetAttributes(p);
                if(attr.HasFlag(FileAttributes.ReparsePoint)){Skip("Link");return;}
                if(attr.HasFlag(FileAttributes.Directory)) {
                    foreach(var child in Directory.EnumerateFileSystemEntries(p)) Walk(child,rel+"/"+Path.GetFileName(child));
                    return;
                }
                var ext=Path.GetExtension(p).TrimStart('.').ToLowerInvariant();
                if(Path.GetFileName(p)==".editorconfig")ext="editorconfig";
                length=new FileInfo(p).Length;if(!Ext.Contains(ext)){Skip("Unsupported type");return;}
                long bytes=new FileInfo(p).Length;
                if(bytes>Cap-size || result.Count>=3000) {Skip("Size or count limit");return;}
                string data;
                if(ext=="pdf") {
                    var raw=File.ReadAllBytes(p);
                    if(!raw.AsSpan().StartsWith("%PDF-"u8)) throw new InvalidDataException();
                    data=Convert.ToBase64String(raw);
                } else {
                    if(ext=="docx") {
                        using var z=ZipFile.OpenRead(p);
                        var entry=z.GetEntry("word/document.xml")??throw new InvalidDataException();
                        if(entry.Length>Cap-size) throw new InvalidDataException();
                        using var stream=entry.Open();
                        using var reader=XmlReader.Create(stream,new(){DtdProcessing=DtdProcessing.Prohibit,MaxCharactersInDocument=Cap});
                        XNamespace w="http://schemas.openxmlformats.org/wordprocessingml/2006/main";
                        data=string.Join("\n",XDocument.Load(reader).Descendants(w+"p").Select(x=>string.Concat(x.Descendants(w+"t").Select(t=>t.Value))));
                    } else {
                        using var reader=new StreamReader(p,new UTF8Encoding(false,true),true);
                        data=reader.ReadToEnd();
                    }
                    if(data.Any(c=>char.IsControl(c)&&c is not ('\n' or '\r' or '\t'))){Skip("Binary data");return;}
                    if(Sensitive(data)){Skip("Possible secret");return;}
                    data=string.Join("\n",data.ReplaceLineEndings("\n").Split('\n').Select((l,i)=>$"{i+1} | {l}"));
                }
                long charge=Math.Max(bytes,Encoding.UTF8.GetByteCount(data));
                if(charge>Cap-size){Skip("Size or count limit");return;}
                size+=charge;var f=new Attachment(rel,bytes,data,ext=="pdf");result.Add(f);report?.Add(new(rel,ext,bytes,"Added",f));
            } catch(Exception e) when(e is IOException or UnauthorizedAccessException or DecoderFallbackException or InvalidDataException or XmlException){Skip(e.GetType().Name);}
        }
        foreach(var p in paths) Walk(Path.GetFullPath(p),Path.GetFileName(Path.TrimEndingDirectorySeparator(p)));
        return result;
    }
}
