using System.Diagnostics;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace Archivar.Desktop;
sealed partial class MainWindow {
    readonly Grid columns=new();
    readonly DockPanel main=new();
    readonly StackPanel analysis=new();
    readonly WrapPanel chips=new();
    readonly ScrollViewer fileStrip=new(){MaxHeight=82,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
    readonly TextBox search=new();
    readonly ComboBox profiles=new();
    readonly TextBlock output=new(){FontSize=50,Foreground=Brushes.Black,FontWeight=FontWeights.SemiBold};
    readonly TextBlock detail=new(){Foreground=Brushes.Black,TextWrapping=TextWrapping.Wrap},context=new(),financial=new();
    readonly ProgressBar ratio=new(){Height=5,Foreground=Color("#573083"),ToolTip="Reasoning / visible output"},outputBar=new(),contextBar=new(),budgetBar=new();
    readonly DispatcherTimer clock=new(){Interval=TimeSpan.FromMilliseconds(400)};
    readonly Stopwatch elapsed=new();
    readonly Canvas orbit=new(){Width=164,Height=164,Visibility=Visibility.Collapsed,RenderTransformOrigin=new Point(.5,.5)};
    string phase="";
    bool generating;
    static TextBlock Label(string value,double size=17)=>new(){Text=value,FontSize=size,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(2,4,2,4)};
    static Border Card(UIElement content,string color)=>new(){Child=content,Background=Color(color),CornerRadius=new CornerRadius(14),Padding=new Thickness(15),Margin=new Thickness(3,5,3,5)};
    void Layout(){
        Dock(root,top,System.Windows.Controls.Dock.Top);root.Children.Add(columns);
        foreach(var width in new[]{210,5,-1,5,285})columns.ColumnDefinitions.Add(new(){Width=width<0?new GridLength(1,GridUnitType.Star):new GridLength(width)});
        void Add(UIElement el,int col){Grid.SetColumn(el,col);columns.Children.Add(el);}
        Add(Card(new ScrollViewer{Content=side,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},"#1C1C26"),0);
        Add(main,2);main.Margin=new Thickness(8,0,8,0);
        Add(new ScrollViewer{Content=analysis,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},4);
        foreach(int col in new[]{1,3})Add(new GridSplitter{HorizontalAlignment=HorizontalAlignment.Stretch,Width=5,Background=Color("#272333"),ResizeDirection=GridResizeDirection.Columns,ResizeBehavior=GridResizeBehavior.PreviousAndNext},col);
        fileStrip.Content=chips;
        var hero=new StackPanel();var head=Label("OUTPUT TOKENS",14);head.Foreground=Brushes.Black;
        hero.Children.Add(head);hero.Children.Add(output);hero.Children.Add(detail);hero.Children.Add(outputBar);hero.Children.Add(ratio);
        analysis.Children.Add(Card(hero,"#B895F5"));
        void Block(string title,TextBlock copy,ProgressBar bar){var p=new StackPanel();p.Children.Add(Label(title,21));copy.TextWrapping=TextWrapping.Wrap;p.Children.Add(copy);p.Children.Add(bar);analysis.Children.Add(Card(p,"#1C1C26"));}
        Block(L("Контекст","Context"),context,contextBar);Block(L("Локальный бюджет","Local budget"),financial,budgetBar);
        Btn(analysis,L("История расходов","Billing history"),Ledger);
        foreach(var bar in new[]{outputBar,contextBar,budgetBar}){bar.Height=5;bar.Margin=new Thickness(0,8,0,8);}
        clock.Tick+=(_,_)=>timerLabel.Text=elapsed.Elapsed.ToString(@"mm\:ss")+"   "+phase;
        SizeChanged+=(_,_)=>{if(ActualWidth/vm.S.Scale<1000&&columns.ColumnDefinitions[4].ActualWidth>0)Toggle(4);};
        meter.FontSize=status.FontSize=14;status.TextWrapping=TextWrapping.Wrap;
    }
    readonly Dictionary<int,double> widths=new();
    void Toggle(int col){var c=columns.ColumnDefinitions[col];bool hide=c.Width.Value>0;
        if(hide)widths[col]=Math.Max(160,c.ActualWidth);
        c.Width=new GridLength(hide?0:widths.GetValueOrDefault(col,col==0?210:285));
        columns.ColumnDefinitions[col==0?1:3].Width=new GridLength(hide?0:5);
    }
    readonly StackPanel engine=new(){HorizontalAlignment=HorizontalAlignment.Center};
    readonly TextBlock timerLabel=Label("",24);
    void StartIndicator(){
        generating=true;phase=L("Отправка запроса","Sending request");elapsed.Restart();clock.Start();engine.Opacity=1;
        if(engine.Children.Count==0){
            var glow=new System.Windows.Shapes.Ellipse{Width=150,Height=150,Fill=new RadialGradientBrush(ColorValue("#77639C"),Colors.Transparent)};
            Canvas.SetLeft(glow,7);Canvas.SetTop(glow,7);orbit.Children.Add(glow);
            for(int i=0;i<3;i++){
                var plane=new Canvas{Width=164,Height=164,RenderTransformOrigin=new Point(.5,.5),RenderTransform=new RotateTransform(18+i*61)};
                var ring=new System.Windows.Shapes.Ellipse{Width=146,Height=58,Stroke=Color("#8864C6"),StrokeThickness=1,Opacity=.85};
                Canvas.SetLeft(ring,9);Canvas.SetTop(ring,53);plane.Children.Add(ring);
                var particle=new System.Windows.Shapes.Ellipse{Width=7,Height=7,Fill=Color("#E2D2FF")};plane.Children.Add(particle);
                var path=Geometry.Parse("M 155,82 A 73,29 0 1 1 9,82 A 73,29 0 1 1 155,82").GetFlattenedPathGeometry();
                foreach(var axis in new[]{PathAnimationSource.X,PathAnimationSource.Y})particle.BeginAnimation(axis==PathAnimationSource.X?Canvas.LeftProperty:Canvas.TopProperty,
                    new DoubleAnimationUsingPath{PathGeometry=path,Source=axis,Duration=TimeSpan.FromSeconds(4+i),RepeatBehavior=RepeatBehavior.Forever});
                orbit.Children.Add(plane);
            }
            var star=new System.Windows.Shapes.Path{Data=Geometry.Parse("M 82,42 Q 86,76 112,82 Q 86,86 82,122 Q 77,88 52,82 Q 77,77 82,42 Z"),Fill=Color("#E4D2FF")};
            star.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(.55,1,TimeSpan.FromSeconds(1.7)){AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever});orbit.Children.Add(star);
            engine.Children.Add(orbit);engine.Children.Add(timerLabel);
        }
        orbit.Visibility=Visibility.Visible;orbit.RenderTransform=new RotateTransform();orbit.RenderTransformOrigin=new Point(.5,.5);
        orbit.RenderTransform.BeginAnimation(RotateTransform.AngleProperty,new DoubleAnimation(0,360,TimeSpan.FromSeconds(40)){RepeatBehavior=RepeatBehavior.Forever});
        engine.BeginAnimation(UIElement.OpacityProperty,null);timerLabel.Text="00:00   "+phase;thread.Children.Add(engine);UpdateStats();
        Dispatcher.BeginInvoke(new Action(()=>{if(generating&&orbit.Visibility==Visibility.Visible)phase=L("Анализ","Analyzing");}));
    }
    static System.Windows.Media.Color ColorValue(string hex)=>(System.Windows.Media.Color)ColorConverter.ConvertFromString(hex);
    void CompactIndicator(){orbit.Visibility=Visibility.Collapsed;}
    async Task EndIndicator(){
        clock.Stop();elapsed.Stop();generating=false;
        engine.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(1,0,TimeSpan.FromMilliseconds(150)));
        await Task.Delay(150);thread.Children.Remove(engine);engine.Children.Clear();orbit.Children.Clear();
        orbit.RenderTransform.BeginAnimation(RotateTransform.AngleProperty,null);
    }
    void SearchBox(){
        ScrollViewer.SetHorizontalScrollBarVisibility(chats,ScrollBarVisibility.Disabled);
        var title=new FrameworkElementFactory(typeof(TextBlock));title.SetValue(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis);
        title.SetBinding(TextBlock.TextProperty,new Binding("Name"));title.SetBinding(FrameworkElement.ToolTipProperty,new Binding("Name"));chats.ItemTemplate=new DataTemplate{VisualTree=title};
search.ToolTip=L("Поиск по названию","Search chat titles");MahApps.Metro.Controls.TextBoxHelper.SetWatermark(search,search.ToolTip.ToString());side.Children.Add(search);
        search.TextChanged+=(_,_)=>{if(chats.ItemsSource!=null)CollectionViewSource.GetDefaultView(chats.ItemsSource).Filter=x=>((Chat)x).Name.Contains(search.Text,StringComparison.CurrentCultureIgnoreCase);};
        chats.ContextMenu=new ContextMenu();chats.PreviewMouseRightButtonDown+=(_,e)=>{if(ItemsControl.ContainerFromElement(chats,(DependencyObject)e.OriginalSource) is ListBoxItem item)item.IsSelected=true;};
    }
    void ChatAction(string label,Action action){var m=new MenuItem{Header=label};m.Click+=async (_,_)=>await Guard(()=>{action();return Task.CompletedTask;});chats.ContextMenu.Items.Add(m);}
    DataTemplate NameTemplate(){
        var text=new FrameworkElementFactory(typeof(TextBlock));
        text.SetBinding(TextBlock.TextProperty,new Binding{Converter=new FriendlyName(vm.S.Lang)});
        return new DataTemplate{VisualTree=text};
    }
    sealed class FriendlyName(string lang):IValueConverter{
        public object Convert(object value,Type type,object parameter,System.Globalization.CultureInfo culture){
            string id=value?.ToString()??"";
            var names=id switch{
                "FREIER DIALOG"=>("Free dialogue","Свободный диалог"),"CODE REVIEW"=>("Code review","Экспертиза кода"),
                "DOKUMENTENANALYSE"=>("Document analysis","Анализ документов"),"NORMENPRÜFUNG"=>("Standards review","Проверка нормативов"),
                "VERGLEICH"=>("Comparison","Сравнение"),"FEHLERSUCHE"=>("Troubleshooting","Поиск ошибок"),
                "FORSCHUNG"=>("Research","Исследование"),"DOKUMENT"=>("Document (AR-02)","Документ (AR-02)"),
                "DIALOG"=>("Dialogue (AR-02)","Диалог (AR-02)"),"EXPERTISE"=>("Expertise (AR-02)","Экспертиза (AR-02)"),
                "Dialogue"=>("Dialogue","Диалог"),"Expertise"=>("Expertise","Экспертиза"),"Maximum"=>("Maximum","Максимум"),
                "Document"=>("Document","Документ"),"Deep research"=>("Deep research","Глубокое исследование"),_=>(id,id)};
            return lang=="RU"?names.Item2:names.Item1;
        }
        public object ConvertBack(object value,Type type,object parameter,System.Globalization.CultureInfo culture)=>Binding.DoNothing;
    }
    void ProfilePicker(){presets.ItemTemplate=NameTemplate();profiles.ItemTemplate=NameTemplate();profiles.ItemsSource=vm.S.Profiles.Keys;profiles.SelectedItem=vm.ProfileName;profiles.ToolTip=L("Профиль генерации","Generation profile");top.Children.Add(profiles);
        profiles.SelectionChanged+=(_,_)=>{if(restoring||profiles.SelectedItem is not string n)return;var p=vm.S.Profiles[n];vm.ProfileName=n;vm.Limit=p.Limit;efforts.SelectedItem=p.Effort.ToUpperInvariant();vm.Effort=p.Effort;vm.Save();Meter();};
    }
    void UpdateStats(){
        var e=vm.Active.SelectedReport;var u=e?.Usage;
        output.Text=u?.Output.ToString("N0")??"—";
        string Money(Entry? v)=>v==null?"—":(v.Confirmed?"":"≈ ")+v.Amount.ToString("0.#####")+" USD";
        string Row(string ru,string en,string? value)=>L(ru,en)+"   "+(value??"—");
        detail.Text=string.Join("\n",Row("Лимит выхода","Output limit",e?.Limit?.ToString("N0")),
            Row("Рассуждения","Reasoning tokens",u?.ReasoningKnown==true?u.Reasoning.ToString("N0"):null),
            Row("Видимый выход","Visible output",u?.ReasoningKnown==true?(u.Output-u.Reasoning).ToString("N0"):null),
            Row("Стоимость","Request cost",Money(e)),Row("Время","Duration",e==null?null:e.Seconds.ToString("F1")+" s"),Row("Завершение","Completion status",e?.Status));
        outputBar.Visibility=e?.Limit>0&&u!=null?Visibility.Visible:Visibility.Collapsed;outputBar.Maximum=e?.Limit??1;outputBar.Value=u?.Output??0;
        ratio.Visibility=u?.ReasoningKnown==true&&u.Output>0?Visibility.Visible:Visibility.Collapsed;ratio.Maximum=Math.Max(1,u?.Output??0);ratio.Value=u?.Reasoning??0;
        var payload=vm.Payload();long estimate=SubQ.Estimate(payload);
        context.Text=$"{L("Следующий запрос","Next request")}\n≈ {estimate:N0} + {vm.Limit:N0} / 4M\n{L("Резерв запроса","Request reserve")}   {vm.Reserve(payload):0.#####} USD";
        contextBar.Maximum=4000000;contextBar.Value=estimate+vm.Limit;
        var ledger=vm.S.Ledger;var paid=ledger.Where(x=>x.Confirmed).Sum(x=>x.Amount);
        financial.Text=string.Join("\n",Row("Последний запрос","Last request",Money(vm.Active.Turns.LastOrDefault(t=>t.Role=="assistant")?.Report)),
            Row("Расходы","Total spending",paid.ToString("0.#####")+" USD"),Row("Зарезервировано","Reserved",(vm.S.Spent-paid).ToString("0.#####")+" USD"),
            Row("Локальный бюджет","Local budget",vm.S.Budget.ToString("0.##")+" USD"),Row("Остаток","Remaining",(vm.S.Budget-vm.S.Spent).ToString("0.#####")+" USD"));
        budgetBar.Maximum=(double)Math.Max(.000001m,vm.S.Budget);budgetBar.Value=(double)vm.S.Spent;
        if(!chips.Children.Cast<Button>().Select(b=>b.Tag as Attachment).SequenceEqual(vm.Pending)){
            chips.Children.Clear();foreach(var f in vm.Pending){var b=Btn(chips,f.Path+"   ×",()=>{if(op==null){vm.Pending.Remove(f);Meter();}});b.Tag=f;b.ToolTip=L("Убрать вложение","Remove attachment");}
        }
    }
}
