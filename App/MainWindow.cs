using Microsoft.Win32;
using System.ComponentModel;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Shapes;
using System.Diagnostics;
namespace Archivar.Desktop;

sealed partial class MainWindow : MahApps.Metro.Controls.MetroWindow {
    readonly Station vm=new(System.IO.Path.Combine(Vault.Root,"station.json"),new SubQ(new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=Timeout.InfiniteTimeSpan}));
    readonly DockPanel root=new();
    readonly ListBox chats=new();
    readonly ComboBox models=new(), efforts=new(), presets=new();
    readonly TextBox draft=new(){AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,MinHeight=78,MaxHeight=180,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
    readonly StackPanel thread=new(), side=new(); readonly WrapPanel top=new(), actions=new();
    readonly ScrollViewer scroll=new(){VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
    readonly TextBlock meter=new(){TextWrapping=TextWrapping.Wrap}, connection=new(), status=new();
    CancellationTokenSource? op;
    static Brush Color(string s)=>(Brush)new BrushConverter().ConvertFromString(s)!;
    string L(string ru,string de)=>vm.L(ru,de);
    public MainWindow() {
        Title="STERNENWERK · ARCHIVAR";Width=1380;Height=840;MinWidth=650;MinHeight=500;
        Application.Current.Resources.MergedDictionaries.Add(new ResourceDictionary{Source=new Uri("/ARCHIVAR;component/Theme.xaml",UriKind.Relative)});
        Background=Color("#14141B");Foreground=Color("#E8E3F0");FontFamily=new FontFamily("Segoe UI Variable, Segoe UI");FontSize=17;
        DataContext=vm;Content=root;root.Margin=new Thickness(10);
        root.LayoutTransform=new ScaleTransform(vm.S.Scale,vm.S.Scale);
        Build();RestoreComposer();
        Loaded+=async (_,_)=>await Guard(async()=>{if(Vault.TestRoot!=null)return;if(Vault.Read().Length==0) EditApiKey(); if(Vault.Read().Length>0) await RefreshModels();});
        Closing+=(_,e)=>{if(op!=null){op.Cancel();e.Cancel=true;}else vm.Save();};
        draft.PreviewKeyDown+=async (_,e)=>{if(e.Key==Key.Enter && Keyboard.Modifiers==ModifierKeys.None){e.Handled=true;await Guard(Send);}};
        draft.TextChanged+=(_,_)=>{vm.Draft=draft.Text;Meter();};
        AllowDrop=true; PreviewDragOver+=(_,e)=>{if(e.Data.GetDataPresent(DataFormats.FileDrop)){e.Effects=DragDropEffects.Copy;e.Handled=true;}};
        PreviewDrop+=async (_,e)=>{if(e.Data.GetData(DataFormats.FileDrop) is string[] paths){e.Handled=true;await Guard(()=>Attach(paths));}};
        chats.SelectionChanged+=(_,_)=>{if(chats.SelectedItem is Chat c && c!=vm.Active){vm.Active=c;visibleTurns=40;RestoreComposer();Render();vm.Save();}};
        models.SelectionChanged+=(_,_)=>{if(!restoring&&models.SelectedItem is string m)vm.Model=m;};
        efforts.SelectionChanged+=(_,_)=>{if(!restoring&&efforts.SelectedItem is string e)vm.Effort=e.ToLowerInvariant();};
        presets.SelectionChanged+=(_,_)=>{if(!restoring&&presets.SelectedItem is string p){vm.Preset=p;Meter();}};
    }
    bool restoring;
    readonly WrapPanel retryBanner=new();
    void RestoreComposer(){
        restoring=true;
        try{draft.Text=vm.Draft;models.ItemsSource=vm.S.Catalog;models.SelectedItem=vm.Model;
            efforts.SelectedItem=vm.Effort.ToUpperInvariant();profiles.SelectedItem=vm.ProfileName;
            if(!vm.S.Presets.ContainsKey(vm.Preset))vm.Preset="FREIER DIALOG";
            presets.SelectedItem=vm.Preset;
        }finally{restoring=false;}Meter();
    }
    internal void CheckOfflineLayout(){
        var e=new Entry(DateTimeOffset.Now,"Smoke",.0094806m,new Usage(12886,0,16384,16384),71.6,"length","subq-savant-1.4","high",16384);
        vm.Active.Turns.Add(new("user","Проверка · Maß"));
        vm.Active.Turns.Add(new("assistant","# Result\n\n| A | B |\n|---|---|\n| 1 | 2 |",Report:e));
        Render();
        foreach(var size in new[]{new Size(900,600),new Size(1380,840)}){Measure(size);Arrange(new Rect(size));UpdateLayout();}
        if(output.Text!=16384.ToString("N0")||output.FontSize!=50||outputBar.Maximum!=16384)throw new InvalidDataException("Output card");
        vm.Active=new Chat();Render();if(output.Text!="—")throw new InvalidDataException("Empty chat card");
    }
    async Task Guard(Func<Task> action){try{await action();}catch(OperationCanceledException){vm.Status=L("Остановлено или истёк тайм-аут","Cancelled or timed out");}catch(Exception e){vm.Status=e.Message;ReadOnly(Title,e.Message);}}
    Button Btn(Panel panel,string label,Action click){var b=new Button{Content=label};b.Click+=async (_,_)=>await Guard(()=>{click();return Task.CompletedTask;});panel.Children.Add(b);return b;}
    Button Async(Panel p,string name,Func<Task> run){var b=new Button{Content=name};b.Click+=async (_,_)=>await Guard(run);p.Children.Add(b);return b;}
    static void Dock(DockPanel p,UIElement child,Dock d){DockPanel.SetDock(child,d);p.Children.Add(child);}
    void Build(){
        Layout();
        var logo=new System.Windows.Shapes.Path{Data=Geometry.Parse("M 21,3 A 18,18 0 1 0 38,24 M 21,8 L 24,18 34,21 24,24 21,34 18,24 8,21 18,18 Z"),Stroke=Color("#B7A1D4"),StrokeThickness=2,Height=42,Width=44,HorizontalAlignment=HorizontalAlignment.Left};
        top.Children.Add(logo);top.Children.Add(new TextBlock{Text="ARCHIVAR",FontSize=23,FontWeight=FontWeights.SemiBold});
        Btn(side,L("Новый диалог","New chat"),()=>{var c=new Chat{Name=L("Диалог ","Chat ")+(vm.S.Chats.Count+1)};vm.S.Chats.Insert(0,c);vm.Save();Select(c);});
        SearchBox();side.Children.Add(chats); Select(vm.Active);
        ChatAction(L("Переименовать","Rename"),()=>{if(Ask(L("Название","Name"),vm.Active.Name) is string n && n.Trim().Length>0){vm.Active.Name=n.Trim();vm.Save();Select(vm.Active);}});
        ChatAction(L("Удалить диалог","Delete chat"),()=>{if(!Yes(vm.Active.Name+" · "+L("Удалить?","Delete?")))return;vm.S.Chats.Remove(vm.Active);if(vm.S.Chats.Count==0)vm.S.Chats.Add(new());Select(vm.S.Chats[0]);vm.Save();});
        ChatAction(L("Экспорт диалога","Export chat"),()=>Export(vm.Active.Turns));
        Btn(top,"☰",()=>Toggle(0)).ToolTip=L("Диалоги","Chats"); Btn(top,"◧",()=>Toggle(4)).ToolTip=L("Статистика","Statistics");
        top.Children.Add(models);models.ToolTip=L("Модель диалога","Chat model");efforts.ToolTip=L("Глубина рассуждений","Reasoning effort");presets.ToolTip=L("Системная инструкция","System instruction"); models.MinWidth=145;
        Async(top,"↻",RefreshModels); top.Children.Add(efforts); efforts.ItemsSource=new[]{"LOW","HIGH","MAX"};efforts.SelectedItem=vm.Effort.ToUpperInvariant();
        top.Children.Add(presets);presets.ItemsSource=vm.S.Presets.Keys;presets.SelectedItem=vm.Preset;
        Btn(top,"✎",()=>{if(Ask(vm.Preset,vm.S.Presets[vm.Preset],true) is string p){vm.S.Presets[vm.Preset]=p;vm.Save();Meter();}});
        ProfilePicker();Btn(top,"⚙",Settings).ToolTip=L("Настройки","Settings");
        top.Children.Add(connection); connection.VerticalAlignment=VerticalAlignment.Center;
        var bottom=new StackPanel();Dock(main,bottom,System.Windows.Controls.Dock.Bottom);
        status.SetBinding(TextBlock.TextProperty,new Binding(nameof(Station.Status)));bottom.Children.Add(status);bottom.Children.Add(retryBanner);retryBanner.Children.Add(Label(L("Режим повтора","Retry mode")));Btn(retryBanner,L("Отменить повтор","Cancel retry"),()=>{if(op==null){vm.CancelRetry();RestoreComposer();vm.Save();}});bottom.Children.Add(fileStrip);bottom.Children.Add(draft);bottom.Children.Add(actions);
        Async(actions,L("Файлы","Files"),async()=>{var d=new OpenFileDialog{Multiselect=true};if(d.ShowDialog(this)==true)await Attach(d.FileNames);});
        Async(actions,L("Папка","Folder"),async()=>{var d=new OpenFolderDialog();if(d.ShowDialog(this)==true)await Attach([d.FolderName]);});
        Btn(actions,L("Снять вложения","Clear"),()=>{vm.Pending.Clear();Meter();});
        var send=Async(actions,L("Отправить","Send"),Send);send.Background=Color("#B895F5");send.Foreground=Brushes.Black;Btn(actions,L("Стоп","Stop"),()=>op?.Cancel());
        var glyphs=new[]{"\uE723","\uE8B7","\uE74D","\uE74A","\uE71A"};
        foreach(var b in actions.Children.OfType<Button>()){
            string title=(string)b.Content;var row=new StackPanel{Orientation=Orientation.Horizontal};
            row.Children.Add(new TextBlock{Text=glyphs[actions.Children.IndexOf(b)],FontFamily=new FontFamily("Segoe MDL2 Assets"),FontSize=21,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,7,0)});
            row.Children.Add(new TextBlock{Text=title,FontSize=18});b.Content=row;b.ToolTip=title;
        }
        scroll.PanningMode=PanningMode.VerticalOnly;main.Children.Add(scroll);scroll.Content=thread;Render();
    }
    void Select(Chat c){search.Clear();chats.ItemsSource=null;chats.ItemsSource=vm.S.Chats;chats.SelectedItem=c;}
    async Task Run(Func<CancellationToken,Task> run){
        if(op!=null)return;
        op=new(TimeSpan.FromMinutes(15));side.IsHitTestVisible=top.IsHitTestVisible=false;Keyboard.ClearFocus();System.Windows.Input.KeyboardNavigation.SetTabNavigation(side,KeyboardNavigationMode.None);System.Windows.Input.KeyboardNavigation.SetTabNavigation(top,KeyboardNavigationMode.None);draft.IsReadOnly=true;
        for(int i=0;i<actions.Children.Count-1;i++) actions.Children[i].IsEnabled=false;
        try{await run(op.Token);}finally{op.Dispose();op=null;side.IsHitTestVisible=top.IsHitTestVisible=true;KeyboardNavigation.SetTabNavigation(side,KeyboardNavigationMode.Continue);KeyboardNavigation.SetTabNavigation(top,KeyboardNavigationMode.Continue);draft.IsReadOnly=false;foreach(UIElement x in actions.Children)x.IsEnabled=true;Meter();}
    }
    async Task RefreshModels(){await Run(async ct=>{
        var key=Vault.Read();if(key.Length==0){EditApiKey();key=Vault.Read();if(key.Length==0)return;}
        connection.Text="○";
        var ids=await vm.Models(key,ct);models.ItemsSource=ids;models.SelectedItem=vm.Model;
        vm.Status=ids.Length==0?L("Для ключа нет совместимых моделей Savant","No compatible Savant models are available for this key."):"";
        connection.Text="● SubQ";connection.Foreground=Color("#78BCA1");
    });}
    async Task Attach(string[] paths){await Run(async ct=>{
        vm.Status=L("Подготовка материалов","Preparing files");var skipped=new List<string>();var report=new List<ImportItem>();var found=await Task.Run(()=>Import.Read(paths,skipped,report),ct);ct.ThrowIfCancellationRequested();
        foreach(var f in found){if(vm.Pending.All(a=>a.Path!=f.Path))vm.Pending.Add(f);else{skipped.Add(f.Path);int at=report.FindIndex(x=>ReferenceEquals(x.File,f));if(at>=0)report[at]=report[at] with{Reason="Already attached",File=null};}}
        vm.Status=L("Добавлено","Added")+" "+vm.Pending.Count+" · "+L("пропущено","skipped")+" "+skipped.Count;
        vm.Save();ImportReport(report);
    });}
    void Meter(){
        retryBanner.Visibility=vm.RetryAt.HasValue?Visibility.Visible:Visibility.Collapsed;
        UpdateStats();
    }
    async Task Send(){
        if(op!=null||string.IsNullOrWhiteSpace(draft.Text))return;vm.Status=L("Подготовка материалов","Preparing files");
        var key=Vault.Read();if(key.Length==0){EditApiKey();key=Vault.Read();if(key.Length==0)return;}
        if(!vm.S.Catalog.Contains(vm.Model)||!SubQ.Compatible(vm.Model)){
            await RefreshModels();if(!vm.S.Catalog.Contains(vm.Model))throw new InvalidOperationException(L("Нет совместимой модели Savant","No compatible Savant model is available."));
        }
        var payload=vm.Payload();
        if(payload.Any(t=>t.Text.Contains(key,StringComparison.Ordinal)||(t.Files?.Any(f=>!f.Pdf&&f.Data.Contains(key,StringComparison.Ordinal))??false)))
            throw new InvalidOperationException(L("Ключ API обнаружен в тексте запроса","API key found in the request"));
        long n=SubQ.Estimate(payload);var files=payload.SelectMany(t=>t.Files??[]).ToList();
        if(!vm.S.Permits(vm.Reserve(payload)))throw new InvalidOperationException(L("Превышен бюджет или предел стоимости одного запроса","Budget or per-request limit exceeded"));
        var message=L("Передать запрос в облако SubQ?","Send this request to the SubQ cloud?")+$"\n≈ {n:N0} tokens · ≈ {vm.Estimate(n):F6} USD · {L("Резерв","Reserved")} {vm.Reserve(payload):F6} USD\n{files.Sum(f=>f.Bytes):N0} B\n"+string.Join("\n",files.Select(f=>$"{f.Path}   {f.Bytes:N0} B"));
        if(!Review(message))return;
        await Run(async ct=>{
            thread.Children.Add(Card(Label(vm.Draft),"#393047"));StartIndicator();var live=new TextBox{IsReadOnly=true,TextWrapping=TextWrapping.Wrap};thread.Children.Add(live);scroll.ScrollToEnd();
            try{await vm.Send(key,payload,s=>{phase=L("Получение ответа","Receiving response");CompactIndicator();live.AppendText(s);if(vm.S.Follow)scroll.ScrollToEnd();},ct);vm.Status=vm.S.Ledger[^1].Status=="length"?L("Достигнут лимит генерации","Output limit reached"):L("Завершено","Completed");}
            finally{await EndIndicator();RestoreComposer();chats.Items.Refresh();Render();}
        });
    }
    string Info(Entry e)=> $"{(e.Confirmed?L("Учтено","Confirmed"):L("Резерв","Reserved"))} · {L("Превышение резерва","Reserve overrun")} {e.Overrun:F7} USD · "+$"{e.Date:g} · {e.Chat} · {e.Status} · {e.Seconds:F1} s · {e.Amount:F7} USD · "+(e.Usage is Usage u?$"{L("вход / кэш / выход / рассуждения","Input / cached / output / reasoning")}  {u.Input} / {(u.CacheKnown?u.Cached.ToString():"—")} / {u.Output} / {(u.ReasoningKnown?u.Reasoning.ToString():"—")}":L("usage неизвестен, локальный резерв","Usage unavailable; cost unconfirmed"));
    void Ledger()=>ReadOnly(L("История расходов","Billing history"),$"{L("Начальные подарочные кредиты (справочно)","Starting credits (reference)")} 15 USD\n{L("Локальный учёт с резервами","Local spending including reserves")} {vm.S.Spent:F7} USD\n\n"+string.Join("\n",vm.S.Ledger.AsEnumerable().Reverse().Select(Info)));
    bool Yes(string s){var(w,p)=Sheet(Title);p.Children.Add(Label(s));Btn(p,L("Да","Yes"),()=>w.DialogResult=true);Btn(p,L("Отмена","Cancel"),()=>w.DialogResult=false);return w.ShowDialog()==true;}
    void Export(IEnumerable<Turn> turns){var d=new SaveFileDialog{Filter="Markdown|*.md|Text|*.txt|JSON|*.json",FileName="ARCHIVAR",AddExtension=true};if(d.ShowDialog(this)==true)File.WriteAllText(d.FileName,Disk.Export(turns.Select(t=>t with{Text=SafeExport(t.Text),Files=t.Files?.Select(f=>f with{Path=SafeExport(f.Path)}).ToList()}),System.IO.Path.GetExtension(d.FileName).ToLowerInvariant()));}
}
