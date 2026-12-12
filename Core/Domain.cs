using System.Text;
using System.Text.Json;
namespace Archivar;

public record Attachment(string Path, long Bytes, string Data, bool Pdf);
public record Turn(string Role, string Text, List<Attachment>? Files = null, Entry? Report = null, bool Superseded=false,int? Parent=null,int? RetryOf=null);
public sealed class Composer {
    public string Text {get;set;}="";
    public List<Attachment> Files {get;set;}=[];
    public int? Retry {get;set;}
    public string? Model {get;set;}
    public string? Profile {get;set;}
    public int? Limit {get;set;}
    public string? Effort {get;set;}
    public string Preset {get;set;}="FREIER DIALOG";
}
public class Chat {
    public Composer Draft {get;set;}=new();
    public Composer? BeforeRetry {get;set;}
    public int? SelectedAnswer {get;set;}
    public Entry? SelectedReport => SelectedAnswer is int i && i>=0 && i<Turns.Count ? Turns[i].Report : Turns.LastOrDefault(t=>t.Role=="assistant")?.Report;

    public string Name { get; set; } = "Dialog";
    public List<Turn> Turns { get; set; } = [];
    public override string ToString() => Name;
}
public record Usage(int Input, int Cached, int Output, int Reasoning, bool ReasoningKnown=true,bool CacheKnown=true);
public record Rates(decimal Input = .10m, decimal Cached = .01m, decimal Output = .50m) {
    public decimal Cost(Usage u) => ((u.Input-u.Cached)*Input + u.Cached*Cached + u.Output*Output)/1000000m;
}
public record Entry(DateTimeOffset Date, string Chat, decimal Amount, Usage? Usage, double Seconds, string Status, string? Model=null, string? Effort=null, int? Limit=null,decimal? Reservation=null){
    public bool Confirmed=>Usage?.CacheKnown==true;
    public decimal Overrun=>Confirmed&&Reservation.HasValue?Math.Max(0,Amount-Reservation.Value):0;
}
public record Profile(string Effort,int Limit);
public class State {
    public int Schema {get;set;}=3;
    public double Scale {get;set;}=1;
    public double ChatSize {get;set;}=18;
    public bool Follow {get;set;}=true;
    public decimal RequestCap {get;set;}=1;
    public string[] Catalog {get;set;}=[];
    public string DefaultModel {get;set;}="subq-savant-1.4";
    public string ProfileName {get;set;}="Dialogue";
    public Dictionary<string,Profile> Profiles {get;set;}=new(){
        ["Dialogue"]=new("low",8192),["Document"]=new("low",32768),
        ["Expertise"]=new("low",65536),["Deep research"]=new("high",65536),["Maximum"]=new("max",131072)};
    public string Lang { get; set; } = "EN";
    public decimal Budget { get; set; } = 1;
    public Rates Prices { get; set; } = new();
    public bool Streaming { get; set; } = true;
    public int MaxTokens { get; set; } = 8192;
    public List<Chat> Chats { get; set; } = [new()];
    public List<Entry> Ledger { get; set; } = [];
    public Dictionary<string,string> Presets { get; set; } = new() {
        ["FREIER DIALOG"]="Answer the user's question clearly in their language.",
        ["CODE REVIEW"]="Review correctness, maintainability and regressions. Rank findings by impact.",
        ["DOKUMENTENANALYSE"]="Summarize requirements, contradictions and gaps.",
        ["NORMENPRÜFUNG"]="Check each requirement against supplied normative text. Identify edition and clause; flag missing verification.",
        ["VERGLEICH"]="Compare the supplied materials point by point and explain differences.",
        ["FEHLERSUCHE"]="Trace likely causes; distinguish observed failures from hypotheses.",
        ["FORSCHUNG"]="Investigate the question, compare evidence and identify open questions."
    };
    public decimal Spent => Ledger.Sum(x=>x.Amount);
    public bool Permits(decimal cost) => cost <= RequestCap && Spent < Budget && Spent + cost <= Budget;
}
public static class Disk {
    public static readonly JsonSerializerOptions Json = new(){ WriteIndented=true, IgnoreReadOnlyProperties=true };
    public static void Put(string path, byte[] bytes) {
        string tmp=path+".new";
        using(var f=new FileStream(tmp,FileMode.Create,FileAccess.Write,FileShare.None)){f.Write(bytes); f.Flush(true);}
        File.Move(tmp,path,true);
    }
    public static State Load(string path) {
        if(!File.Exists(path))return new();
        var bytes=File.ReadAllBytes(path);
        var state=JsonSerializer.Deserialize<State>(bytes)??throw new InvalidDataException();
        using var doc=JsonDocument.Parse(bytes);
        if(!doc.RootElement.TryGetProperty("Schema",out _)){
            string backup=path+".AR01.bak";
            if(!File.Exists(backup))File.Copy(path,backup);
            state.Profiles["AR-01"]=new("high",state.MaxTokens);
            state.MaxTokens=8192;
        }
        if(state.Schema<3){
            var backup=path+".AR02.bak";
            if(!File.Exists(backup))File.Copy(path,backup);
            if(state.Chats.Count>0)state.Chats[0].Draft.Limit??=state.MaxTokens;
        }
        foreach(var pair in new State().Profiles)state.Profiles.TryAdd(pair.Key,pair.Value);
        if(state.Lang!="RU")state.Lang="EN";
        state.Schema=3;
        return state;
    }
    public static void Save(string path, State state) => Put(path,JsonSerializer.SerializeToUtf8Bytes(state,Json));
    public static string Export(IEnumerable<Turn> turns,string ext) {
        var items=turns.Select(t=>new {role=t.Role,text=t.Text,files=t.Files?.Select(f=>f.Path).ToArray()}).ToArray();
        return ext==".json"?JsonSerializer.Serialize(items,Json):string.Join("\n\n",items.Select(x=>(ext==".md"?"## ":"")+x.role+"\n"+x.text+(x.files?.Length>0?"\n["+string.Join(", ",x.files)+"]":"")));
    }
}

