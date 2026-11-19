namespace VideoLibrarySystemVlc.Models;

public sealed class ProfileDocument
{
	public string ActiveProfileId { get; set; } = "default";
	public List<MediaProfile> Profiles { get; set; } = [];
}

public sealed class MediaProfile
{
	public string Id { get; set; } = string.Empty;
	public string Name { get; set; } = string.Empty;
	public PlaybackSnapshot? Playback { get; set; }
	public Dictionary<string, string> ArtworkByItemId { get; set; } = new(StringComparer.OrdinalIgnoreCase);
	public List<LibraryRoot> AdditionalRoots { get; set; } = [];
	public List<MediaItem> AdditionalMediaItems { get; set; } = [];
}
