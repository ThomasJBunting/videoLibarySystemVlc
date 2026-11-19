using System.Windows;

namespace VideoLibrarySystemVlc;

public partial class ProfileNameDialog : Window
{
	public string ProfileName { get; private set; } = string.Empty;

	public ProfileNameDialog(string title, string prompt, string initialName)
	{
		InitializeComponent();
		Title = title;
		PromptText.Text = prompt;
		NameTextBox.Text = initialName;
		Loaded += (_, _) =>
		{
			NameTextBox.Focus();
			NameTextBox.SelectAll();
		};
	}

	private void Ok_Click(object sender, RoutedEventArgs e)
	{
		var name = NameTextBox.Text.Trim();
		if (string.IsNullOrWhiteSpace(name))
		{
			NameTextBox.Focus();
			return;
		}

		ProfileName = name;
		DialogResult = true;
	}

	private void Cancel_Click(object sender, RoutedEventArgs e)
	{
		DialogResult = false;
	}
}
