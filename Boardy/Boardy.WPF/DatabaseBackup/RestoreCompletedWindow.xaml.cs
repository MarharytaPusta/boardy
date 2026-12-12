using System.ComponentModel;
using System.Windows;

namespace Boardy.WPF.DatabaseBackup;

public partial class RestoreCompletedWindow : Window
{
    private bool _restartRequested;

    public RestoreCompletedWindow()
    {
        InitializeComponent();
    }

    private void Restart_Click(object sender, RoutedEventArgs e)
    {
        _restartRequested = true;
        Close();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (!_restartRequested)
        {
            e.Cancel = true;
        }
    }
}
