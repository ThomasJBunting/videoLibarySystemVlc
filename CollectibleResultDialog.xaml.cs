using System.Windows;
using System.Windows.Media.Imaging;

namespace VideoLibrarySystemVlc;

public partial class CollectibleResultDialog : Window
{
	public CollectibleResultDialog(string title, string message, string? imagePath = null)
	{
		InitializeComponent();
		Title = title;
		HeadingText.Text = title;
		MessageText.Text = message;

		if (!string.IsNullOrWhiteSpace(imagePath))
		{
			var image = TryLoadImage(imagePath);
			if (image is not null)
			{
				CollectibleImage.Source = image;
				ImageBorder.Visibility = Visibility.Visible;
			}
		}
	}

	private static BitmapImage? TryLoadImage(string imagePath)
	{
		try
		{
			var uri = imagePath.StartsWith("pack://", StringComparison.OrdinalIgnoreCase)
				? new Uri(imagePath, UriKind.Absolute)
				: new Uri(imagePath, UriKind.Absolute);

			var image = new BitmapImage();
			image.BeginInit();
			image.CacheOption = BitmapCacheOption.OnLoad;
			if (imagePath.StartsWith("pack://", StringComparison.OrdinalIgnoreCase))
			{
				var resourceStream = System.Windows.Application.GetResourceStream(uri);
				if (resourceStream?.Stream is null)
				{
					return null;
				}
				image.StreamSource = resourceStream.Stream;
			}
			else
			{
				if (!System.IO.File.Exists(imagePath))
				{
					return null;
				}
				image.UriSource = uri;
			}
			image.EndInit();
			image.Freeze();
			return image;
		}
		catch
		{
			return null;
		}
	}

	private void Close_Click(object sender, RoutedEventArgs e)
	{
		Close();
	}
}
