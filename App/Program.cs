using System.Security.Cryptography;
using System.Text;
namespace Archivar.Desktop;
static class Program {
    [STAThread] public static void Main(string[] args) {
        if(args.SequenceEqual(new[]{"--self-test"})){
            var folder=Directory.CreateTempSubdirectory("ARCHIVAR-smoke");
            try {
                Vault.TestRoot=folder.FullName;
                Vault.Set("offline-probe");if(Vault.Read()!="offline-probe")throw new InvalidDataException();
                Vault.Delete();if(Vault.Read()!="")throw new InvalidDataException();
                var app=new Application();var window=new MainWindow();
                window.CheckOfflineLayout();window.Close();
                app.Shutdown();
            } catch {Environment.ExitCode=1;} finally {folder.Delete(true);}
            return;
        }
        using var mutex=new Mutex(true,@"Local\Sternenwerk.Archivar.AR01",out bool owner);
        if(!owner){MessageBox.Show("ARCHIVAR is already open.");return;}
        try { var app=new Application(); app.Run(new MainWindow()); }
        catch(Exception e){MessageBox.Show("ARCHIVAR · "+e.GetType().Name+"\n"+e.Message);}
    }
}
static class Vault {
    internal static string? TestRoot;
    public static string Root=>TestRoot??Directory.CreateDirectory(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"STERNENWERK","ARCHIVAR")).FullName;
    static string PathKey=>Path.Combine(Root,"user.dpapi");
    public static string Read()=>File.Exists(PathKey)?Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(PathKey),null,DataProtectionScope.CurrentUser)):"";
    public static void Set(string key)=>Disk.Put(PathKey,ProtectedData.Protect(Encoding.UTF8.GetBytes(key),null,DataProtectionScope.CurrentUser));
    public static void Delete()=>File.Delete(PathKey);
}
