using System.ComponentModel;
using System.Diagnostics;
using System.Text;
namespace Archivar.Desktop;
sealed class Station : INotifyPropertyChanged {
    readonly string path;
    readonly IChatApi api;
    public State S {get;}
    public Chat Active {get;set;}
    public List<Attachment> Pending=>Active.Draft.Files;
    public string Preset {get=>Active.Draft.Preset;set=>Active.Draft.Preset=value;}
    public string Model {get=>Active.Draft.Model??S.DefaultModel;set=>Active.Draft.Model=value;}
    public string ProfileName {get=>Active.Draft.Profile??S.ProfileName;set=>Active.Draft.Profile=value;}
    public int Limit {get=>Active.Draft.Limit??S.Profiles[ProfileName].Limit;set=>Active.Draft.Limit=value;}
    public string Effort {get=>Active.Draft.Effort??S.Profiles[ProfileName].Effort;set=>Active.Draft.Effort=value;}
    public string Draft {get=>Active.Draft.Text;set=>Active.Draft.Text=value;}
    string status="";
    public string Status {get=>status; set { status=value; PropertyChanged?.Invoke(this,new(nameof(Status))); }}
    public event PropertyChangedEventHandler? PropertyChanged;
    public Station(string path,IChatApi api){this.path=path;this.api=api;S=Disk.Load(path); if(S.Chats.Count==0) S.Chats.Add(new()); Active=S.Chats[0];}
    public void Save()=>Disk.Save(path,S);
    public string L(string ru,string de)=>S.Lang=="RU"?ru:de;
    public async Task<string[]> Models(string key,CancellationToken ct){
        if(string.IsNullOrWhiteSpace(key))throw new InvalidOperationException(L("Введите ключ SubQ","Enter your SubQ API key"));
        var ids=(await api.Models(key,ct)).Where(SubQ.Compatible).Distinct().ToArray();
        S.Catalog=ids;if(!ids.Contains(Model)&&ids.Length>0)Model=ids[0];Save();return ids;
    }
    public int? RetryAt {get=>Active.Draft.Retry;set=>Active.Draft.Retry=value;}
    public void BeginRetry(int index){
        if(index<0||index>=Active.Turns.Count||Active.Turns[index].Role!="user")throw new ArgumentOutOfRangeException(nameof(index));
        Active.BeforeRetry??=Active.Draft;
        var source=Active.Turns[index];
        Active.Draft=new(){Text=source.Text,Files=[..(source.Files??[])],Retry=index,Model=Model,Effort=Effort,Profile=ProfileName,Limit=Limit,Preset=Preset};
    }
    public void CancelRetry(){if(Active.BeforeRetry!=null){Active.Draft=Active.BeforeRetry;Active.BeforeRetry=null;}}
    public List<Turn> Payload(){
        var history=new Stack<Turn>();int i=RetryAt is int r?(Active.Turns[r].Parent??r-1):Active.Turns.Count-1;
        while(i>=0){var t=Active.Turns[i];if(!t.Superseded&&(t.Text.Length>0||t.Files?.Count>0))history.Push(t);
            i=t.Parent is int parent&&parent<i?parent:i-1;}
        return [new("system",S.Presets.GetValueOrDefault(Preset,S.Presets["FREIER DIALOG"])+"\nCite file and page or line when possible. Mark uncertainty. Answer in the user's language."),..history,new("user",Draft,[..Pending])];
    }
    public decimal Reserve(List<Turn> turns)=>Estimate(SubQ.ReserveInput(turns,Limit));
    public decimal Estimate(long tokens)=> (tokens*S.Prices.Input+Limit*S.Prices.Output)/1000000m;
    public async Task Send(string key,List<Turn> payload,Action<string> render,CancellationToken ct) {
        if(string.IsNullOrWhiteSpace(key))throw new InvalidOperationException(L("Введите ключ SubQ","Enter your SubQ API key"));
        var input=SubQ.Estimate(payload); decimal reserve=Reserve(payload);
        if(!SubQ.Compatible(Model)||!S.Catalog.Contains(Model))throw new InvalidOperationException(L("Обновите список моделей Savant","Refresh the Savant model list"));
        if(!S.Permits(reserve)||input+Limit>4000000) throw new InvalidOperationException(L("Лимит бюджета или контекста","Budget or context limit exceeded"));
        var entry=new Entry(DateTimeOffset.Now,Active.Name,reserve,null,0,"reserve",Model,Effort,Limit);
        S.Ledger.Add(entry); Save();
        var timer=Stopwatch.StartNew(); Usage? actual=null; string outcome="interrupted";
        var answer=new StringBuilder();
        try {
            await api.Stream(key,Model,Effort,Limit,payload,s=>{answer.Append(s);render(s);},u=>actual=u,f=>outcome=f,ct,S.Streaming);
            if(outcome=="interrupted") outcome="done";
        } catch(HttpRequestException e) when(e.StatusCode is System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.BadRequest or System.Net.HttpStatusCode.Forbidden or System.Net.HttpStatusCode.TooManyRequests){
            outcome=((int)e.StatusCode.Value).ToString();throw;
        } catch(OperationCanceledException){outcome="cancelled";throw;} catch {outcome="error";throw;} finally {
            var report=entry with{Usage=actual,Amount=actual==null?reserve:actual.CacheKnown?S.Prices.Cost(actual):Math.Max(reserve,S.Prices.Cost(actual)),Reservation=reserve,Seconds=timer.Elapsed.TotalSeconds,Status=outcome};
            if(Active.Turns.Count==0 && (Active.Name=="Dialog"||Active.Name.StartsWith("Диалог ")||Active.Name.StartsWith("Chat "))){
                var title=System.Text.RegularExpressions.Regex.Replace(Draft.Trim(),@"[\s#*_>`|]+"," ").Trim();
                if(title.Length>0)Active.Name=title[..Math.Min(52,title.Length)];
            }
            var user=payload[^1];
            if(RetryAt is int source)user=user with{Parent=Active.Turns[source].Parent??source-1,RetryOf=source};
            Active.Turns.Add(user);
            Active.Turns.Add(new("assistant",answer.ToString(),Report:report));
            Active.SelectedAnswer=Active.Turns.Count-1;
            if(Active.BeforeRetry!=null)CancelRetry();else{Pending.Clear();Draft="";RetryAt=null;}
            S.Ledger[^1]=report;
            Save();
        }
    }
}
