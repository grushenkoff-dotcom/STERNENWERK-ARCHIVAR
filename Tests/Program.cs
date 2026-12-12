using Archivar;
using System.Net;
using System.Text;
using System.Text.Json;
using System.IO.Compression;

static void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS "+name);}
const string usage="""{"prompt_tokens":100,"completion_tokens":40,"prompt_tokens_details":{"cached_tokens":50},"completion_tokens_details":{"reasoning_tokens":30}}""";
var handler=new Mock();using var client=new HttpClient(handler);var api=new SubQ(client);
handler.Reply=(r,ct)=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent("""{"data":[{"id":"subq-savant-1.4"}]}""")});
Check((await api.Models("test",default)).Single()=="subq-savant-1.4" && handler.Path=="/v1/models","models endpoint");
List<Turn> turns=[new("user","Проверка",[new("spec/a.pdf",4,"JVBERg==",true)])];
string text="",reason="";Usage? measured=null;
Task Send(CancellationToken ct,bool stream=true)=>api.Stream("test","subq-savant-1.4","low",500,turns,s=>text+=s,u=>measured=u,f=>reason=f,ct,stream);
handler.Reply=async (r,ct)=>{
    using var body=JsonDocument.Parse(await r.Content!.ReadAsStringAsync(ct));var j=body.RootElement;
    Check(j.EnumerateObject().Count()==5&&j.GetProperty("reasoning_effort").GetString()=="low"&&j.GetProperty("max_tokens").GetInt32()==500,"request contract");
    Check(j.GetProperty("messages")[0].GetProperty("content")[2].GetProperty("file").GetProperty("filename").GetString()=="spec/a.pdf","PDF part");
    string events="data: {\"choices\":[{\"delta\":{\"reasoning\":\"hidden\"}}]}\n\ndata: {\"choices\":[{\"delta\":{\"content\":\"Привет\"},\"finish_reason\":\"stop\"}]}\n\ndata: {\"choices\":[],\"usage\":"+usage+"}\n\ndata: [DONE]\n\n";
    return new(HttpStatusCode.OK){Content=new StringContent(events,Encoding.UTF8,"text/event-stream")};
};
await Send(default); Check(text=="Привет"&&reason=="stop"&&handler.Path=="/v1/chat/completions","stream and UTF-8");
Check(measured==new Usage(100,50,40,30)&&new Rates().Cost(measured!)==.0000255m,"cached and reasoning billing");
handler.Reply=async (_,ct)=>{await Task.Delay(Timeout.Infinite,ct);return new();};
using(var stop=new CancellationTokenSource(30)){try{await Send(stop.Token);throw new Exception("cancel missing");}catch(OperationCanceledException){Check(true,"cancel");}}
handler.Reply=(_,_)=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.TooManyRequests));
try{await Send(default);throw new Exception("missing 429");}catch(HttpRequestException e){Check(e.StatusCode==HttpStatusCode.TooManyRequests,"HTTP error");}
handler.Reply=(_,_)=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent("{\"choices\":[{\"message\":{\"content\":null},\"finish_reason\":\"length\"}],\"usage\":"+usage+"}")});
await Send(default,false);Check(reason=="length","recover, JSON and reasoning-only answer");
var dir=Directory.CreateTempSubdirectory("ArchivarTest");
try {
    string At(string n)=>Path.Combine(dir.FullName,n);
    Directory.CreateDirectory(At("bin"));File.WriteAllText(At("bin/a.cs"),"ignored");
    File.WriteAllText(At("notes.md"),"Стена"); File.WriteAllText(At(".env"),"ignored");
    File.WriteAllText(At("credentials.json"),"{}");File.WriteAllText(At("a.py"),"password = 'example'");File.WriteAllBytes(At("bad.txt"),[0,1,2]);
    using(var z=ZipFile.Open(At("doc.docx"),ZipArchiveMode.Create)){using var w=new StreamWriter(z.CreateEntry("word/document.xml").Open());w.Write("""<w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main"><w:p><w:r><w:t>Размер</w:t></w:r></w:p></w:document>""");}
    var files=Import.Read([dir.FullName],[]);Check(files.Count==2&&files.Any(x=>x.Data=="1 | Размер")&&files.Any(x=>x.Path.EndsWith("/notes.md")),"recursive import, DOCX and exclusions");
    var s=new State();s.Chats[0].Turns.AddRange(turns);s.Ledger.Add(new(DateTimeOffset.Now,"chat",1,null,1,"reserve"));
    Check(!s.Permits(.01m),"budget stop");s.Budget=2;Check(s.Permits(.1m),"explicit budget increase");
    Disk.Save(At("state.json"),s);var reopened=Disk.Load(At("state.json"));Check(reopened.Chats[0].Turns.Single().Text=="Проверка"&&reopened.Spent==1,"history and ledger");
    foreach(var ext in new[]{".json",".md",".txt"}){var result=Disk.Export(turns,ext);Check(result.Contains("spec/a.pdf")&&!result.Contains("JVBERg"),"export "+ext);}
}finally{dir.Delete(true);}
var upgrade=Directory.CreateTempSubdirectory("AR02");
try {
    var path=Path.Combine(upgrade.FullName,"station.json");
    string legacy="""{"Lang":"DE","Budget":0.45,"MaxTokens":27000,"Chats":[{"Name":"Alt","Turns":[]}],"Ledger":[]}""";
    File.WriteAllText(path,legacy);
    var vm=new Archivar.Desktop.Station(path,api);
    Check(vm.S.Lang=="EN"&&vm.S.Budget==.45m&&File.ReadAllText(path+".AR01.bak")==legacy,"legacy and exact backup");
    Check(vm.S.Profiles["AR-01"].Limit==27000&&vm.S.MaxTokens==8192&&vm.Effort=="low"&&vm.S.Profiles["Maximum"]==new Profile("max",131072),"generation profiles");
    handler.Reply=(_,_)=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent("""{"data":[{"id":"subq-savant-1.4"},{"id":"subq-savant-latest"},{"id":"subq-snap-1.3"},{"id":"other"}]}""")});
    var ids=await vm.Models("test",default);Check(ids.SequenceEqual(new[]{"subq-savant-1.4","subq-savant-latest"}),"compatible catalog");
    vm.Model=ids[1];handler.Reply=(_,_)=>throw new HttpRequestException("offline");
    try{await vm.Models("test",default);}catch(HttpRequestException){}
    Check(vm.Model==ids[1]&&vm.S.Catalog.SequenceEqual(ids),"offline refresh preserves selected model and cache");
    vm.Draft="Audit";vm.Pending.Add(new("src/demo.cs",2,"ok",false));vm.S.Streaming=false;vm.Limit=16384;
    handler.Reply=(_,_)=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent("""{"choices":[{"message":{"content":null},"finish_reason":"length"}],"usage":{"prompt_tokens":12886,"completion_tokens":16384,"prompt_tokens_details":{"cached_tokens":0},"completion_tokens_details":{"reasoning_tokens":16384}}}""")});
    await vm.Send("test",vm.Payload(),_=>{},default);
    var last=vm.Active.Turns.Last();Check(last.Text==""&&last.Report?.Status=="length"&&last.Report.Usage?.Output==16384&&last.Report.Amount==.0094806m,"reasoning-only audit");
    vm.Draft="Unsaved idea";var otherFile=new Attachment("memo.txt",1,"a",false);vm.Pending.Add(otherFile);
    vm.BeginRetry(0);vm.Draft="Edited";vm.CancelRetry();Check(vm.Draft=="Unsaved idea"&&ReferenceEquals(vm.Pending.Single(),otherFile),"cancel retry restores original draft");
    var firstChat=vm.Active;var otherChat=new Chat();vm.S.Chats.Add(otherChat);vm.Active=otherChat;vm.Draft="Second";vm.Limit=321;
    Check(vm.Active.SelectedReport==null,"empty chat never borrows historical usage");
    vm.Active=firstChat;Check(vm.Draft=="Unsaved idea"&&vm.Pending.Single()==otherFile&&vm.Limit==16384,"switch restores attachments, draft and options");
    vm.BeginRetry(0);vm.Draft="Short audit";vm.Save();
    var persisted=Disk.Load(path);Check(persisted.Chats[0].Draft.Retry==0&&persisted.Chats[0].BeforeRetry?.Text=="Unsaved idea"&&persisted.Chats[1].Draft.Limit==321,"drafts and retry across restarts");
    var retry=vm.Payload();Check(retry.Count==2&&retry.Last().Files?.Single().Path=="src/demo.cs","retry attachment snapshot");
    vm.S.Streaming=true;
    handler.Reply=(_,_)=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent("data: {\"choices\":[{\"delta\":{\"content\":\"Teil\"}}]}\n\n")});
    try{await vm.Send("test",retry,_=>{},default);throw new Exception("incomplete stream");}catch(EndOfStreamException){}
    Check(vm.Active.Turns.Count(t=>t.Role=="user")==2&&vm.Active.Turns[0].Text=="Audit"&&vm.Active.Turns[2].RetryOf==0&&vm.Active.Turns[1]==last&&vm.Active.Turns.Last().Text=="Teil"&&vm.Active.Turns.Last().Report?.Status=="error","partial answer and immutable previous attempt");
    Check(vm.S.Ledger.Last().Usage==null&&vm.S.Ledger.Last().Amount>0,"unknown cost reserved");
    handler.Reply=async (_,ct)=>{await Task.Delay(Timeout.Infinite,ct);return new();};vm.Draft="Cancel";
    using(var cancel=new CancellationTokenSource(30)){try{await vm.Send("test",vm.Payload(),_=>{},cancel.Token);}catch(OperationCanceledException){}}
    Check(Disk.Load(path).Chats[0].Turns.Last().Report?.Status=="cancelled","cancel history persisted");
    vm.Active.SelectedAnswer=1;vm.Limit=12;Check(vm.Active.SelectedReport?.Limit==16384&&vm.Active.SelectedReport.Usage?.Output==16384,"historical limit and answer selection");
    string markdown="# Title\n\n**Complete answer**";Check(AnswerText.Export(markdown,".md")==markdown&&AnswerText.Plain(markdown).Contains("Complete answer")&&!AnswerText.Export(markdown,".txt").Contains("**"),"copy and standalone exports");
    foreach(var broken in new[]{"null","[]","{}", "{\"prompt_tokens\":-1,\"completion_tokens\":0}","{\"prompt_tokens\":1,\"completion_tokens\":99999999999}","{\"prompt_tokens\":\"3\",\"completion_tokens\":2}" }){
        measured=null;text="";
        handler.Reply=(_,_)=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent("data: {\"choices\":[{\"delta\":{\"content\":\"text\"}}],\"usage\":"+broken+"}\n\ndata: [DONE]\n\n")});
        await Send(default);Check(text=="text"&&measured==null,"invalid usage preserves visible text");
    }
    handler.Reply=(_,_)=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent("""{"choices":[{"message":{"content":"ok"},"finish_reason":"stop"}],"usage":{"prompt_tokens":10,"completion_tokens":5,"prompt_tokens_details":{"cached_tokens":20},"completion_tokens_details":{"reasoning_tokens":"?"}}}""")});
    await Send(default,false);Check(measured is {CacheKnown:false,ReasoningKnown:false,Output:5},"invalid optional counts remain unknown");
    vm.S.Streaming=false;vm.Limit=10;vm.Draft="Cost";vm.S.Budget=vm.S.Spent+.005m;
    handler.Reply=(_,_)=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent("""{"choices":[{"message":{"content":"ok"},"finish_reason":"stop"}],"usage":{"prompt_tokens":200000,"completion_tokens":1,"prompt_tokens_details":{"cached_tokens":0}}}""")});
    await vm.Send("test",vm.Payload(),_=>{},default);Check(vm.S.Ledger[^1].Overrun>0&&!vm.S.Permits(.000001m),"actual overrun retained and budget locked");
    Check(SubQ.ReserveInput(turns,500)==3999500,"PDF reserves remaining input window");
    Check(SubQ.ReserveInput([new("user","abc")],100)>SubQ.Estimate([new("user","abc")]),"text reserve includes framing");
    handler.Reply=(_,_)=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent("""{"data":[{"id":"subq-snap-1.3"}]}""")});
    Check((await vm.Models("test",default)).Length==0&&vm.S.Catalog.Length==0,"successful empty compatible catalog");
    var project=Directory.GetCurrentDirectory();var included=Import.Read([project],[]);
    foreach(string f in new[]{"Core/Import.cs","Tests/Program.cs","Directory.Build.props","App/app.manifest","START-ARCHIVAR.cmd"})
        Check(included.Any(x=>x.Path.EndsWith("/"+f,StringComparison.OrdinalIgnoreCase)),"self import "+f);
    var migration=Path.Combine(upgrade.FullName,"AR02.json");
    string older="""{"Schema":2,"Lang":"DE","ProfileName":"DOKUMENT","Budget":0.7,"Profiles":{"DOKUMENT":{"Effort":"max","Limit":777}}}""";
    File.WriteAllText(migration,older);var migrated=Disk.Load(migration);
    Check(migrated.Lang=="EN"&&migrated.Profiles["DOKUMENT"].Limit==777&&migrated.Budget==.7m&&File.ReadAllText(migration+".AR02.bak")==older,"AR-02 migration preserves custom limits and backup");
    for(int i=0;i<1200;i++)vm.Active.Turns.Add(new("user",new string('ö',1024)));
    vm.Save();Check(Disk.Load(path).Chats[0].Turns.Count==vm.Active.Turns.Count,"large UTF-8 history");
    vm.S.RequestCap=.000001m;Check(!vm.S.Permits(.01m),"per-request limit");
}finally{upgrade.Delete(true);}
sealed class Mock:HttpMessageHandler{
    public string? Path;
    public Func<HttpRequestMessage,CancellationToken,Task<HttpResponseMessage>> Reply=null!;
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r,CancellationToken ct){Path=r.RequestUri!.AbsolutePath;return Reply(r,ct);}
}
