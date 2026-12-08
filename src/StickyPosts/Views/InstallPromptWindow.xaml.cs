using System.Windows;

namespace StickyPosts.Views;

public partial class InstallPromptWindow : Window
{
    public InstallPromptWindow()
    {
        InitializeComponent();
    }

    private void OnInstallClick(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
    }

    private void OnKeepPortableClick(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
