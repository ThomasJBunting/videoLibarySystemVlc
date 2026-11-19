using System.Text.Json;
using VideoLibrarySystemVlc.Models;

namespace VideoLibrarySystemVlc.Services;

public sealed class ProfileStore
{
	private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

	public ProfileDocument LoadOrCreate()
	{
		Directory.CreateDirectory(AppPaths.BaseFolder);
		if (!File.Exists(AppPaths.ProfilesFile))
		{
			return new ProfileDocument();
		}

		try
		{
			var document = JsonSerializer.Deserialize<ProfileDocument>(File.ReadAllText(AppPaths.ProfilesFile), Options) ?? new ProfileDocument();
			document.Profiles ??= [];
			document.ActiveProfileId = string.IsNullOrWhiteSpace(document.ActiveProfileId) ? "default" : document.ActiveProfileId;
			document.DefaultProfileName = string.IsNullOrWhiteSpace(document.DefaultProfileName) ? "Default" : document.DefaultProfileName.Trim();
			return document;
		}
		catch
		{
			return new ProfileDocument();
		}
	}

	public void Save(ProfileDocument document)
	{
		Directory.CreateDirectory(AppPaths.BaseFolder);
		File.WriteAllText(AppPaths.ProfilesFile, JsonSerializer.Serialize(document, Options));
	}

	public AppState Apply(AppState baseState, MediaProfile? profile)
	{
		if (profile is null)
		{
			return Clone(baseState);
		}

		var effective = Clone(baseState);
		if (profile.Playback is not null)
		{
			effective.Playback = Clone(profile.Playback);
		}

		foreach (var root in profile.AdditionalRoots)
		{
			if (!effective.Settings.LibraryRoots.Any(x => string.Equals(x.Path, root.Path, StringComparison.OrdinalIgnoreCase) && x.Kind == root.Kind))
			{
				effective.Settings.LibraryRoots.Add(Clone(root));
			}
		}

		foreach (var item in profile.AdditionalMediaItems)
		{
			if (!effective.MediaItems.Any(x => string.Equals(x.Id, item.Id, StringComparison.OrdinalIgnoreCase)))
			{
				effective.MediaItems.Add(Clone(item));
			}
		}

		foreach (var artwork in profile.ArtworkByItemId)
		{
			var item = effective.MediaItems.FirstOrDefault(x => string.Equals(x.Id, artwork.Key, StringComparison.OrdinalIgnoreCase));
			if (item is not null)
			{
				item.ArtworkPath = artwork.Value;
			}
		}

		return effective;
	}

	public void Capture(AppState baseState, AppState effectiveState, MediaProfile profile)
	{
		profile.Playback = Clone(effectiveState.Playback);

		profile.AdditionalRoots = effectiveState.Settings.LibraryRoots
			.Where(root => !baseState.Settings.LibraryRoots.Any(baseRoot =>
				baseRoot.Kind == root.Kind && string.Equals(baseRoot.Path, root.Path, StringComparison.OrdinalIgnoreCase)))
			.Select(Clone)
			.ToList();

		profile.AdditionalMediaItems = effectiveState.MediaItems
			.Where(item => !baseState.MediaItems.Any(baseItem => string.Equals(baseItem.Id, item.Id, StringComparison.OrdinalIgnoreCase)))
			.Select(Clone)
			.ToList();

		var baseById = baseState.MediaItems.ToDictionary(x => x.Id, StringComparer.OrdinalIgnoreCase);
		foreach (var item in effectiveState.MediaItems)
		{
			if (baseById.TryGetValue(item.Id, out var baseItem) &&
				!string.Equals(baseItem.ArtworkPath, item.ArtworkPath, StringComparison.Ordinal))
			{
				profile.ArtworkByItemId[item.Id] = item.ArtworkPath ?? string.Empty;
			}
		}
	}

	private static T Clone<T>(T value) => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value, Options), Options)!;
}
