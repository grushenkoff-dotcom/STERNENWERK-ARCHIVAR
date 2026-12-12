using System.Diagnostics;
using System.Globalization;
namespace Archivar.Desktop;
sealed partial class MainWindow {
    void Settings(){
        var(w,host)=Sheet(L("Настройки","Settings"));w.Width=Math.Min(930,SystemParameters.WorkArea.Width);w.MaxHeight=SystemParameters.WorkArea.Height*.94;
        var nav=new WrapPanel();host.Children.Add(nav);
        var pages=new List<StackPanel>();
        StackPanel Page(string name,string title,string hint){
            var box=new StackPanel();var p=new StackPanel();
            box.Children.Add(Card(p,"#1C1C26"));host.Children.Add(box);pages.Add(box);
            p.Children.Add(Label(title,25));p.Children.Add(Label(hint,15));box.Visibility=pages.Count==1?Visibility.Visible:Visibility.Collapsed;
            Btn(nav,name,()=>{foreach(var page in pages)page.Visibility=page==box?Visibility.Visible:Visibility.Collapsed;});return p;
        }
        var s=vm.S;
        var a=Page(L("Общие","General"),L("Общие","General"),L("Язык применяется после перезапуска. Масштаб и шрифт можно проверить сразу.","Language changes after restart."));
        var lang=new ComboBox{ItemsSource=new[]{"EN","RU"},SelectedItem=s.Lang};a.Children.Add(lang);
        Slider Range(Panel panel,string title,double min,double max,double current,double step){
            var caption=Label(title+"  "+current);panel.Children.Add(caption);var slider=new Slider{Minimum=min,Maximum=max,TickFrequency=step,IsSnapToTickEnabled=true,Value=current,Height=42,ToolTip=title};slider.ValueChanged+=(_,_)=>caption.Text=title+"  "+slider.Value.ToString("0");panel.Children.Add(slider);return slider;
        }
        var appearance=Page(L("Внешний вид","Appearance"),L("Внешний вид","Appearance"),L("Масштаб и размер текста","Interface scale and chat text size"));
        var scale=Range(appearance,L("Масштаб, %","Scale, %"),80,150,s.Scale*100,5);
        var size=Range(appearance,L("Размер текста","Text size"),14,28,s.ChatSize,1);
        var sample=Label(L("Расчётное сопротивление материала","Design resistance of the material"),size.Value);appearance.Children.Add(sample);size.ValueChanged+=(_,_)=>sample.FontSize=size.Value;
        var follow=new CheckBox{Content=L("Прокручивать за ответом","Follow the response"),IsChecked=s.Follow};a.Children.Add(follow);
        var intel=Page(L("Интеллект","Intelligence"),L("Генерация","Generation"),L("Профиль задаёт глубину и предел выхода. Системная инструкция выбирается независимо.","Profiles set reasoning effort and output limit. Task presets control instructions."));
        intel.Children.Add(Label(L("Модель по умолчанию","Default model")));var model=new ComboBox{ItemsSource=s.Catalog.Append(s.DefaultModel).Distinct().ToArray(),SelectedItem=s.DefaultModel};intel.Children.Add(model);
        var stream=new CheckBox{Content=L("Потоковый вывод","Stream responses"),IsChecked=s.Streaming};intel.Children.Add(stream);
        var editors=new Dictionary<string,(ComboBox,TextBox)>();
        foreach(var pair in s.Profiles){var row=new WrapPanel();intel.Children.Add(row);row.Children.Add(Label((string)new FriendlyName(s.Lang).Convert(pair.Key,typeof(string),"",CultureInfo.CurrentCulture)));var effort=new ComboBox{ItemsSource=new[]{"LOW","HIGH","MAX"},SelectedItem=pair.Value.Effort.ToUpperInvariant()};row.Children.Add(effort);
            var limit=new TextBox{Text=pair.Value.Limit.ToString(),Width=104,ToolTip="max_tokens"};row.Children.Add(limit);var price=Label("",14);row.Children.Add(price);
            void Price()=>price.Text=int.TryParse(limit.Text,out int n)?$"≤ {s.Prices.Output*n/1000000m:F6} USD "+L("за выход","output"):"—";
            Price();limit.TextChanged+=(_,_)=>Price();editors.Add(pair.Key,(effort,limit));}
        Btn(intel,L("Рабочие пресеты","Edit task presets"),EditPresets);
        var fin=Page(L("Финансы","Billing"),L("Финансы","Billing"),L("Локальные суммы в USD. Вход и выход тарифицируются отдельно. Лимит запроса включает оба.","Local amounts in USD. The request cap includes input and output."));
        var budget=Field(fin,L("Бюджет","Budget"),s.Budget.ToString());var cap=Field(fin,L("Предел одного запроса","Per-request limit"),s.RequestCap.ToString());
        var input=Field(fin,L("Вход / 1M","Input / 1M"),s.Prices.Input.ToString());var cache=Field(fin,L("Кэш / 1M","Cache / 1M"),s.Prices.Cached.ToString());var outputRate=Field(fin,L("Выход / 1M","Output / 1M"),s.Prices.Output.ToString());Btn(fin,L("История расходов","Billing history"),Ledger);
        var sec=Page(L("Безопасность","Security"),L("Безопасность","Security"),L("DPAPI привязывает ключ к профилю Windows. Документы передаются SubQ после подтверждения.","Windows DPAPI protects your key. Documents are transmitted after confirmation."));
        var keyStatus=Label("");sec.Children.Add(keyStatus);void KeyStatus()=>keyStatus.Text=Vault.Read().Length>0?L("Ключ сохранён","Key stored"):L("Ключ отсутствует","No key stored");KeyStatus();Btn(sec,"API Key",()=>{EditApiKey();KeyStatus();});Async(sec,L("Проверить соединение","Check connection"),async()=>{await RefreshModels();keyStatus.Text=connection.Text;});
        Btn(sec,L("Открыть папку данных","Open data folder"),()=>Process.Start(new ProcessStartInfo(Vault.Root){UseShellExecute=true}));
        var about=Page(L("О программе","About"),"✦  ARCHIVAR","STERNENWERK · AR-03 · FEINSCHLIFF\nEx scientia lux.");
        about.Children.Add(Label($".NET {Environment.Version} · win-x64\nMahApps.Metro · MIT\nMarkdig · BSD-2-Clause",15));
        Btn(about,"SubQ Docs ↗",()=>Process.Start(new ProcessStartInfo("https://docs.subq.ai/"){UseShellExecute=true}));
        Btn(host,L("Сохранить настройки","Save settings"),()=>{
            decimal Read(TextBox t)=>decimal.TryParse(t.Text.Replace(',','.'),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var n)&&n>=0?n:throw new FormatException("USD ≥ 0");
            var rates=new Rates(Read(input),Read(cache),Read(outputRate));var b=Read(budget);var c=Read(cap);
            var profilesNew=editors.ToDictionary(x=>x.Key,x=>int.TryParse(x.Value.Item2.Text,out var limit)&&limit is >=1 and <=4000000?new Profile(((string)x.Value.Item1.SelectedItem).ToLowerInvariant(),limit):throw new FormatException("max_tokens 1…4 000 000"));
            s.Profiles=profilesNew;s.Prices=rates;s.Budget=b;s.RequestCap=c;s.Lang=(string)lang.SelectedItem;s.Streaming=stream.IsChecked==true;s.Scale=scale.Value/100;s.ChatSize=size.Value;s.Follow=follow.IsChecked==true;s.DefaultModel=(string)model.SelectedItem;
            var pf=s.Profiles[vm.ProfileName];vm.Effort=pf.Effort;efforts.SelectedItem=vm.Effort.ToUpperInvariant();vm.Limit=pf.Limit;vm.Save();root.LayoutTransform=new ScaleTransform(s.Scale,s.Scale);Render();w.Close();
        });w.ShowDialog();
    }
    void EditPresets(){
        var(w,p)=Sheet(L("Рабочие пресеты","Task presets"));var list=new ComboBox{ItemTemplate=NameTemplate()};p.Children.Add(list);
        var prompt=Field(p,L("Системная инструкция","System instruction"),"",true);
        void Reload(string n){list.ItemsSource=vm.S.Presets.Keys.ToArray();list.SelectedItem=n;presets.ItemsSource=vm.S.Presets.Keys.ToArray();presets.SelectedItem=n;vm.Save();}
        list.SelectionChanged+=(_,_)=>{if(list.SelectedItem is string n)prompt.Text=vm.S.Presets[n];};Reload(vm.Preset);
        Btn(p,L("Сохранить инструкцию","Save instruction"),()=>{vm.S.Presets[(string)list.SelectedItem]=prompt.Text;vm.Save();});
        void Name(bool rename){var old=(string)list.SelectedItem;if(rename&&new State().Presets.ContainsKey(old))return;
            var n=Ask(L("Название","Name"),rename?old:"")?.Trim();if(string.IsNullOrEmpty(n)||vm.S.Presets.ContainsKey(n))return;
            vm.S.Presets[n]=prompt.Text;if(rename)vm.S.Presets.Remove(old);Reload(n);}
        Btn(p,L("Создать","Create"),()=>Name(false));Btn(p,L("Переименовать","Rename"),()=>Name(true));
        Btn(p,L("Удалить","Delete"),()=>{string n=(string)list.SelectedItem;if(new State().Presets.ContainsKey(n)||!Yes(n+"?"))return;vm.S.Presets.Remove(n);Reload("FREIER DIALOG");});w.ShowDialog();
    }
}
