namespace SingTune;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        Loc.Current.SetLanguage(Loc.Detect());
        try
        {
            var w=new MainWindow(e.Args);
            MainWindow=w;
            w.Show();
        }
        catch(Exception ex)
        {
            MessageBox.Show(ex.GetBaseException().Message,Loc.Current.StartupErrorTitle,MessageBoxButton.OK,MessageBoxImage.Error);
            Shutdown(1);
        }
    }
}
