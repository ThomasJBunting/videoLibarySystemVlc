using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace VideoLibrarySystemVlc.Models;

public sealed class ProfileDocument
{
	public string ActiveProfileId { get; set; } = "default";
	public string DefaultProfileName { get; set; } = "Default";
	public List<MediaProfile> Profiles { get; set; } = [];
}

public sealed class MediaProfile : INotifyPropertyChanged
{
	public string Id { get; set; } = string.Empty;

	private string name = string.Empty;
	public string Name
	{
		get => name;
		set
		{
			if (name == value)
			{
				return;
			}

			name = value;
			PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Name)));
		}
	}
	public PlaybackSnapshot? Playback { get; set; }
	public Dictionary<string, string> ArtworkByItemId { get; set; } = new(StringComparer.OrdinalIgnoreCase);
	public List<LibraryRoot> AdditionalRoots { get; set; } = [];
	public List<MediaItem> AdditionalMediaItems { get; set; } = [];

	public event PropertyChangedEventHandler? PropertyChanged;
}
