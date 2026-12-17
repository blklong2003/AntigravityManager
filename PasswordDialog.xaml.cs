using System.Windows;

namespace AntigravityManager;

public partial class PasswordDialog : Window
{
    public PasswordDialog()
    {
        InitializeComponent();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        using var password = PasswordBox.SecurePassword;
        if (password.Length == 0)
        {
            MessageBox.Show(this, "请输入密码。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        try
        {
            CredentialStore.Save(InstanceCatalog.ExtraUser, password);
            PasswordBox.Clear();
            DialogResult = true;
        }
        catch (Exception exception)
        {
            MessageBox.Show(this, MainWindow.ErrorText(exception), "保存失败", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}
