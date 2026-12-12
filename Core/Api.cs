using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
namespace Archivar;

public interface IChatApi {
    Task<string[]> Models(string key,CancellationToken ct);
    Task Stream(string key,string model,string effort,int max,List<Turn> turns,Action<string> delta,Action<Usage> usage,Action<string> finish,CancellationToken ct,bool streaming=true);
}
public sealed class SubQ(HttpClient http) : IChatApi {
    HttpRequestMessage Request(HttpMethod method,string path,string key) {
        var r=new HttpRequestMessage(method,new Uri("https://api.subq.ai/v1/"+path));
        r.Headers.Authorization=new AuthenticationHeaderValue("Bearer",key); return r;
    }
    public async Task<string[]> Models(string key,CancellationToken ct) {
        using var r=Request(HttpMethod.Get,"models",key);
        using var response=await http.SendAsync(r,ct);
        response.EnsureSuccessStatusCode();
        using var doc=JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        return doc.RootElement.GetProperty("data").EnumerateArray().Select(x=>x.GetProperty("id").GetString()!).ToArray();
    }
    static object Content(Turn t) {
        if(t.Files is not {Count:>0}) return t.Text;
        var parts=new List<object>{new {type="text",text=t.Text}};
        foreach(var f in t.Files) {
            parts.Add(new {type="text",text="FILE "+f.Path+"\n"+(f.Pdf?"":f.Data)});
            if(f.Pdf) parts.Add(new {type="file",file=new {filename=f.Path,file_data="data:application/pdf;base64,"+f.Data}});
        }
        return parts;
    }
    sealed record TokenCount(long Value);
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Turn,TokenCount> historySizes=new();
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Attachment,TokenCount> fileSizes=new();
    public static long Estimate(IEnumerable<Turn> turns) => turns.Sum(t=>historySizes.GetValue(t,turn=>
        new TokenCount(8L+(Encoding.UTF8.GetByteCount(turn.Text)+2L)/3+
        (turn.Files?.Sum(f=>fileSizes.GetValue(f,file=>new TokenCount(8L+file.Path.Length+
        (file.Pdf?file.Bytes:(Encoding.UTF8.GetByteCount(file.Data)+2L)/3))).Value)??0))).Value);
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<string,TokenCount> utf8Sizes=new();
    static long Bytes(string s)=>utf8Sizes.GetValue(s,v=>new TokenCount(Encoding.UTF8.GetByteCount(v))).Value;
    public static long ReserveInput(IEnumerable<Turn> turns,int limit){
        var items=turns.ToList();
        long remaining=Math.Max(0,4000000-limit);
        // PDF decoding and image tokenization happen on the server.
        if(items.Any(t=>t.Files?.Any(f=>f.Pdf)==true))return remaining;
        long bytes=128+items.Sum(t=>64L+Bytes(t.Role)+Bytes(t.Text)+
            (t.Files?.Sum(f=>64L+Bytes(f.Path)+Bytes(f.Data))??0));
        return Math.Min(remaining,bytes);
    }
    public static bool Compatible(string? id)=>id!=null&&System.Text.RegularExpressions.Regex.IsMatch(id,@"^subq-savant-(latest|[0-9]+(?:\.[0-9]+)+)$");
    public async Task Stream(string key,string model,string effort,int max,List<Turn> turns,Action<string> delta,Action<Usage> usage,Action<string> finish,CancellationToken ct,bool streaming=true) {
        using var r=Request(HttpMethod.Post,"chat/completions",key);
        r.Content=JsonContent.Create(new {model,messages=turns.Select(t=>new {role=t.Role,content=Content(t)}),reasoning_effort=effort,max_tokens=max,stream=streaming});
        using var response=await http.SendAsync(r,HttpCompletionOption.ResponseHeadersRead,ct);
        response.EnsureSuccessStatusCode();
        if(!streaming) {
            using var body=JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            var root=body.RootElement;
            ReadUsage(root,usage);
            var choice=root.GetProperty("choices")[0];
            if(choice.GetProperty("message").GetProperty("content").GetString() is string content) delta(content);
            finish(choice.GetProperty("finish_reason").GetString()??"done");return;
        }
        using var reader=new StreamReader(await response.Content.ReadAsStreamAsync(ct));
        var eventData=new StringBuilder();
        while(true){
            string? line=await reader.ReadLineAsync(ct);
            if(!string.IsNullOrEmpty(line)){
                if(line.StartsWith("data:",StringComparison.Ordinal))eventData.AppendLine(line[5..].TrimStart());
                continue;
            }
            if(eventData.Length==0){if(line==null)break;continue;}
            string data=eventData.ToString().Trim();eventData.Clear();
            if(data=="[DONE]")return;
            using var doc=JsonDocument.Parse(data);
            var j=doc.RootElement;
            if(j.ValueKind!=JsonValueKind.Object)continue;
            if(j.TryGetProperty("error",out _)) throw new InvalidDataException("SubQ SSE error");
            ReadUsage(j,usage);
            if(j.TryGetProperty("choices",out var choices)&&choices.ValueKind==JsonValueKind.Array) foreach(var c in choices.EnumerateArray()) {
                if(c.ValueKind!=JsonValueKind.Object)continue;
                if(c.TryGetProperty("delta",out var d)&&d.ValueKind==JsonValueKind.Object&&d.TryGetProperty("content",out var s)&&s.ValueKind==JsonValueKind.String) delta(s.GetString()!);
                if(c.TryGetProperty("finish_reason",out var f)&&f.ValueKind==JsonValueKind.String) finish(f.GetString()!);
            }
        }
        throw new EndOfStreamException("SSE");
    }
    static void ReadUsage(JsonElement j,Action<Usage> emit){
        if(j.ValueKind!=JsonValueKind.Object||!j.TryGetProperty("usage",out var u)||u.ValueKind!=JsonValueKind.Object)return;
        static int? Count(JsonElement obj,string key,int max){
            if(obj.ValueKind==JsonValueKind.Object&&obj.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.Number&&
                v.TryGetInt32(out int n)&&n>=0&&n<=max)return n;
            return null;
        }
        var input=Count(u,"prompt_tokens",4000000);var output=Count(u,"completion_tokens",4000000);
        if(input is not int i||output is not int o||i+o>4000000)return;
        u.TryGetProperty("prompt_tokens_details",out var p);
        u.TryGetProperty("completion_tokens_details",out var c);
        var cached=Count(p,"cached_tokens",i);var thought=Count(c,"reasoning_tokens",o);
        emit(new(i,cached??0,o,thought??0,thought.HasValue,cached.HasValue||i==0));
    }
}
