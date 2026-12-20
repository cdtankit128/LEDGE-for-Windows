namespace Ledge.App.Views;

using System.Windows;
using Ledge.App.ViewModels;

public partial class SettingsWindow : Window
{
    public SettingsWindow()
    {
        InitializeComponent();
        if (App.SettingsViewModel != null)
        {
            DataContext = App.SettingsViewModel;
        }
    }

    private void ResetButton_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is SettingsViewModel vm)
        {
            vm.ResetToDefaults();
        }
    }

    private async void DoneButton_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is SettingsViewModel vm)
        {
            await vm.SaveSettingsAsync();
        }
        Close();
    }
}
