using System.Windows.Documents;
using System.Text.RegularExpressions;
using System.Globalization;
namespace Archivar.Desktop;
sealed partial class MainWindow {
    (Window,StackPanel) Sheet(string title){
        var panel=new StackPanel{Margin=new Thickness(22),LayoutTransform=new ScaleTransform(vm.S.Scale,vm.S.Scale)};
        var w=new MahApps.Metro.Controls.MetroWindow{Title=title,Owner=this,FontSize=17,Width=Math.Min(760,SystemParameters.WorkArea.Width),FontFamily=FontFamily,SizeToContent=SizeToContent.Height,MaxHeight=680,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Background,Foreground=Foreground,Content=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}};
        return(w,panel);
    }
    static TextBox Field(Panel p,string label,string value,bool multi=false){
        p.Children.Add(new TextBlock{Text=label});
        var box=new TextBox{Text=value,AcceptsReturn=multi,TextWrapping=TextWrapping.Wrap,Height=multi?200:double.NaN,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        p.Children.Add(box);return box;
    }
    string? Ask(string label,string value,bool multi=false){
        var(w,p)=Sheet(label);var box=Field(p,label,value,multi);Btn(p,"OK",()=>w.DialogResult=true);return w.ShowDialog()==true?box.Text:null;
    }
    bool Review(string value){
        var(w,p)=Sheet(L("Подтверждение передачи","Confirm transfer"));
        var box=Field(p,L("Данные запроса, включая историю","Request and conversation history"),value,true);box.IsReadOnly=true;
        Btn(p,L("Передать в SubQ","Send to SubQ"),()=>w.DialogResult=true);
        Btn(p,L("Отмена","Cancel"),()=>w.DialogResult=false);return w.ShowDialog()==true;
    }
    void ReadOnly(string title,string value){var(w,p)=Sheet(title);Field(p,"",value,true).IsReadOnly=true;Btn(p,"OK",()=>w.Close());w.ShowDialog();}
    void EditApiKey(){
        var(w,p)=Sheet("SubQ API");p.Children.Add(new TextBlock{Text=L("Введите ключ SubQ","Enter your SubQ API key")});
        var box=new PasswordBox();p.Children.Add(box);Btn(p,L("Сохранить","Save"),()=>{if(box.Password.Trim().Length==0)return;Vault.Set(box.Password.Trim());vm.S.Catalog=[];vm.Save();models.ItemsSource=null;connection.Text="○";w.DialogResult=true;});
        Btn(p,L("Удалить ключ","Delete key"),()=>{if(Yes(L("Удалить сохранённый ключ?","Delete the stored key?"))){Vault.Delete();vm.S.Catalog=[];vm.Save();models.ItemsSource=null;connection.Text="○";w.Close();}});w.ShowDialog();
    }
    string Reason(string r)=>r switch{
        "Excluded path"=>L("Исключённый путь",r),"Binary data"=>L("Двоичные данные",r),"Possible secret"=>L("Возможный секрет",r),"Unsupported type"=>L("Тип не поддерживается",r),
        "Added"=>L("Добавлено",r),"Link"=>L("Ссылка",r),"Already attached"=>L("Уже прикреплён",r),"Size or count limit"=>L("Лимит размера или количества",r),_=>r};
    void ImportReport(List<ImportItem> rows){
        var(w,p)=Sheet(L("Отчёт об импорте","Import report"));
        var list=new ListBox{Height=230,ItemsSource=rows.Select(x=>$"{Reason(x.Reason)}   ·   {x.Path}   ·   {x.Kind}   ·   {x.Bytes?.ToString("N0")??"—"} B").ToArray()};
        p.Children.Add(list);var preview=Field(p,L("Предпросмотр","Preview"),"",true);preview.IsReadOnly=true;
        list.SelectionChanged+=(_,_)=>{if(list.SelectedIndex<0)return;var f=rows[list.SelectedIndex].File;
            preview.Text=f==null?L("Исключено из запроса","Excluded from the request"):f.Pdf?"PDF · "+f.Path:f.Data[..Math.Min(f.Data.Length,20000)];};
        Btn(p,"OK",()=>w.Close());w.ShowDialog();
    }
}
