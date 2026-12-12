using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using MdTable=Markdig.Extensions.Tables.Table;
using MdRow=Markdig.Extensions.Tables.TableRow;
using MdCell=Markdig.Extensions.Tables.TableCell;
using System.Windows.Documents;
using System.Windows.Controls.Primitives;
namespace Archivar.Desktop;
sealed partial class MainWindow {
    static readonly MarkdownPipeline MarkdownRules=new MarkdownPipelineBuilder().UsePipeTables().DisableHtml().Build();
    int visibleTurns=40;
    static string Plain(ContainerInline? value){
        if(value==null)return "";
        var text=new System.Text.StringBuilder();
        foreach(var i in value)text.Append(i switch{LiteralInline l=>l.Content.ToString(),CodeInline c=>c.Content,LineBreakInline=>"\n",ContainerInline nested=>Plain(nested),_=>i.ToString()});return text.ToString();
    }
    void MarkdownBlocks(Panel panel,ContainerBlock blocks){
        var doc=new FlowDocument{PagePadding=new Thickness(1),FontFamily=FontFamily,FontSize=vm.S.ChatSize,Foreground=Foreground};
        AddBlocks(doc.Blocks,blocks);
        panel.Children.Add(new RichTextBox{Document=doc,IsReadOnly=true,IsDocumentEnabled=true,BorderThickness=new Thickness(0),
            Background=Brushes.Transparent,Padding=new Thickness(0),VerticalScrollBarVisibility=ScrollBarVisibility.Disabled});
    }
    void AddBlocks(BlockCollection target,ContainerBlock source){
        foreach(var block in source){
            switch(block){
                case CodeBlock code:
                    string value=code.Lines.ToString();var box=new StackPanel();
                    var copy=Btn(box,"⧉",()=>Clipboard.SetText(value));copy.ToolTip=L("Копировать код","Copy code");copy.HorizontalAlignment=HorizontalAlignment.Right;copy.MinHeight=26;copy.Padding=new Thickness(5,1,5,1);
                    box.Children.Add(new TextBox{Text=value,FontFamily=new FontFamily("Consolas"),FontSize=vm.S.ChatSize-1,IsReadOnly=true,TextWrapping=TextWrapping.NoWrap,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto});
                    target.Add(new BlockUIContainer(Card(box,"#14141B")));break;
                case MdTable table:
                    var grid=new System.Windows.Documents.Table{CellSpacing=1};var group=new TableRowGroup();grid.RowGroups.Add(group);
                    foreach(var raw in table.OfType<MdRow>()){
                        var row=new System.Windows.Documents.TableRow();group.Rows.Add(row);
                        foreach(var md in raw.OfType<MdCell>()){var cell=new System.Windows.Documents.TableCell{Padding=new Thickness(5),Background=Color(raw.IsHeader?"#393047":"#272333")};row.Cells.Add(cell);AddBlocks(cell.Blocks,md);}
                    }
                    target.Add(grid);break;
                case Markdig.Syntax.ListBlock list:
                    var items=new System.Windows.Documents.List{MarkerStyle=list.IsOrdered?TextMarkerStyle.Decimal:TextMarkerStyle.Disc};
                    if(int.TryParse(list.OrderedStart,out int start)&&start>0)items.StartIndex=start;
                    foreach(var md in list.OfType<ListItemBlock>()){var item=new System.Windows.Documents.ListItem();AddBlocks(item.Blocks,md);items.ListItems.Add(item);}
                    target.Add(items);break;
                case LeafBlock leaf:
                    var para=new Paragraph{Margin=new Thickness(0,4,0,4)};
                    if(block is HeadingBlock){para.FontSize=vm.S.ChatSize+5;para.FontWeight=FontWeights.SemiBold;}
                    if(leaf.Inline!=null)foreach(var i in leaf.Inline){
                        if(i is EmphasisInline em){var run=new Run(Plain(em));if(em.DelimiterCount>1)para.Inlines.Add(new Bold(run));else para.Inlines.Add(new Italic(run));}
                        else if(i is CodeInline ci)para.Inlines.Add(new Run(ci.Content){FontFamily=new FontFamily("Consolas"),Foreground=Color("#C6A9FF")});
                        else para.Inlines.Add(new Run(i switch{LiteralInline l=>l.Content.ToString(),LineBreakInline=>"\n",ContainerInline c=>Plain(c),_=>i.ToString()}));
                    }
                    target.Add(para);break;
                case ContainerBlock nested:AddBlocks(target,nested);break;
            }
        }
    }
    void Render(bool end=true){
        thread.Children.Clear();var turns=vm.Active.Turns;int skip=Math.Max(0,turns.Count-visibleTurns);
        if(skip>0)Btn(thread,L("Предыдущие сообщения","Earlier messages"),()=>{visibleTurns+=40;Render(false);});
        for(int i=skip;i<turns.Count;i++){
            var turn=turns[i];var p=new StackPanel();bool user=turn.Role=="user";thread.Children.Add(Card(p,user?"#393047":"#1C1C26"));
            var head=new WrapPanel();p.Children.Add(head);head.Children.Add(Label(user?L("Вы","You"):"SAVANT",16));
            if(turn.RetryOf is int original)head.Children.Add(Label(L("Повтор хода","Retry of turn")+" "+(original+1),14));
            int selected=i;
            if(!user)p.PreviewMouseDown+=(_,_)=>{vm.Active.SelectedAnswer=selected;UpdateStats();};
            foreach(var file in turn.Files??[])p.Children.Add(Card(Label(file.Path,14),"#272333"));
            MarkdownBlocks(p,Markdown.Parse(turn.Text,MarkdownRules));
            if(turn.Report is Entry r){
                if(r.Status=="length")p.Children.Add(Label(turn.Text.Length>0?L("Ответ незавершён: исчерпан лимит генерации.","Partial answer: output limit reached."):
                    r.Usage is {ReasoningKnown:true} u && u.Output==u.Reasoning?L("Модель исчерпала лимит генерации на рассуждения и не сформировала ответ","The model used its output limit on reasoning and returned no visible answer."):L("Исчерпан лимит, видимый ответ отсутствует.","Output limit reached with no visible answer.")));
                p.Children.Add(Label($"{r.Model} · {r.Effort} · {r.Status} · {r.Seconds:F1} s · {r.Usage?.Output.ToString("N0")??"—"} tokens · {(!r.Confirmed?"≈ ":"")}{r.Amount:F7} USD",14));
            }
            if(!user){
                var bar=new WrapPanel();p.Children.Add(bar);
                Btn(bar,L("Копировать","Copy"),()=>Clipboard.SetText(AnswerText.Plain(turn.Text)));
                Btn(bar,L("Копировать Markdown","Copy Markdown"),()=>Clipboard.SetText(turn.Text));
                Btn(bar,L("Экспорт","Export"),()=>ExportAnswer(turn));
                int index=turns.FindLastIndex(i,t=>t.Role=="user");
                if(index>=0)Btn(bar,L("Повторить","Retry"),()=>{if(op==null){vm.BeginRetry(index);RestoreComposer();vm.Save();draft.Focus();}});
                Btn(bar,L("Подробности","Details"),()=>ReadOnly(L("Подробности","Details"),turn.Report==null?"—":Info(turn.Report)));
            }
        }
        Meter();if(end)scroll.ScrollToEnd();else scroll.ScrollToTop();
    }
    void ExportAnswer(Turn turn){
        var dialog=new Microsoft.Win32.SaveFileDialog{Filter="Markdown|*.md|Text|*.txt",FileName="ARCHIVAR",AddExtension=true};
        if(dialog.ShowDialog(this)==true)File.WriteAllText(dialog.FileName,SafeExport(AnswerText.Export(turn.Text,System.IO.Path.GetExtension(dialog.FileName))));
    }
    static string SafeExport(string text){var key=Vault.Read();return Import.Redact(key.Length>0?text.Replace(key,"[redacted]",StringComparison.Ordinal):text);}
}
