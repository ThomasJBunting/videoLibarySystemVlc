using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms;
using VideoLibrarySystemVlc.Models;
using VideoLibrarySystemVlc.Services;
using VideoLibrarySystemVlc.Themes;

namespace VideoLibrarySystemVlc;



public partial class MainWindow : Window, INotifyPropertyChanged
{
	private readonly JsonStateStore stateStore = new();
	private readonly MediaScanner mediaScanner = new();
	private readonly ArtworkResolver artworkResolver = new();
	private readonly VlcLocator vlcLocator;
	private readonly VlcLauncher vlcLauncher;
	private readonly ProfileStore profileStore = new();
	private AppState baseAppState;
	private AppState appState;
	private ProfileDocument profileDocument;
	private ObservableCollection<MediaProfile> availableProfiles = [];
	private MediaProfile? selectedProfile;
	private MediaProfile? selectedSettingsProfile;
	private readonly System.Drawing.Icon trayIconImage;
	private readonly NotifyIcon trayIcon;
	private readonly System.Windows.Threading.DispatcherTimer lateFeeAlertPulseTimer;
	private readonly Random lateFeeAlertRandom = new();
	private readonly string[] lateFeeAlertMessages =
	[
		"Pay Your Late Fee",
		"Restore Your Honor",
		"Pay the Local-Latency Tax",
		"Out-Localize Blockbuster",
		"Submit a Very Serious Apology",
		"Redeem Your Rental Shame",
		"Activate VHS Justice",
		"Late Fee Redemption"
	];
	private bool lateFeeAlertColorHighContrast = false;
	private double lateFeeAlertRotation = 0;
	private int lateFeeAlertEffectIndex = 0;
	private int lateFeeAlertTextIndex = 0;
	private int lateFeeAlertShakePhase = 0;
	private bool lateFeeAlertShaking = false;
	private DateTime lateFeeAlertLastEffectUtc = DateTime.MinValue;
	private const int LateFeeAlertEffectWindowMs = 1000;
	private const int LateFeeAlertEffectTickMs = 850;

	private static System.Windows.Media.Brush CreateLateFeeStripedBrush(System.Windows.Media.Color primary, System.Windows.Media.Color accent)
	{
		var stops = new System.Windows.Media.GradientStopCollection
		{
			new(primary, 0.0),
			new(accent, 0.5),
			new(primary, 1.0)
		};

		return new System.Windows.Media.LinearGradientBrush(stops, 45)
		{
			MappingMode = System.Windows.Media.BrushMappingMode.RelativeToBoundingBox,
			SpreadMethod = System.Windows.Media.GradientSpreadMethod.Repeat
		};
	}

	private static System.Windows.Media.Brush CreateLateFeeFlashBrush()
	{
		return new System.Windows.Media.LinearGradientBrush(
			new System.Windows.Media.GradientStopCollection
			{
				new(System.Windows.Media.Color.FromRgb(255, 255, 68), 0.0),
				new(System.Windows.Media.Color.FromRgb(255, 90, 90), 0.3),
				new(System.Windows.Media.Color.FromRgb(255, 0, 0), 1.0)
			},
			45);
	}
	private void ApplyLateFeeEffect(System.Windows.Controls.Button alertButton, int effectIndex)
	{
		lateFeeAlertEffectIndex = effectIndex;
		lateFeeAlertTextIndex = lateFeeAlertRandom.Next(lateFeeAlertMessages.Length);
		alertButton.Content = lateFeeAlertMessages[lateFeeAlertTextIndex];
		alertButton.BorderThickness = new Thickness(3);
		alertButton.Width = 230;
		alertButton.Height = 42;
		alertButton.Foreground = System.Windows.Media.Brushes.White;

		switch (effectIndex)
		{
			case 0:
				alertButton.Background = CreateLateFeeStripedBrush(System.Windows.Media.Color.FromRgb(255, 68, 68), System.Windows.Media.Color.FromRgb(255, 201, 40));
				alertButton.BorderBrush = System.Windows.Media.Brushes.Yellow;
				alertButton.RenderTransform = new System.Windows.Media.RotateTransform(9);
				break;
			case 1:
				alertButton.Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(220, 38, 38));
				alertButton.BorderBrush = System.Windows.Media.Brushes.White;
				alertButton.RenderTransform = new System.Windows.Media.TransformGroup
				{
					Children =
					[
						new System.Windows.Media.RotateTransform(18),
						new System.Windows.Media.TranslateTransform(10, -6),
						new System.Windows.Media.ScaleTransform(1.08, 1.08)
					]
				};
				break;
			case 2:
				alertButton.Background = CreateLateFeeFlashBrush();
				alertButton.BorderBrush = System.Windows.Media.Brushes.Orange;
				alertButton.RenderTransform = new System.Windows.Media.TransformGroup
				{
					Children =
					[
						new System.Windows.Media.RotateTransform(-25),
						new System.Windows.Media.ScaleTransform(1.12, 0.92)
					]
				};
				break;
			case 3:
				alertButton.Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(120, 20, 20));
				alertButton.BorderBrush = System.Windows.Media.Brushes.Cyan;
				alertButton.RenderTransform = new System.Windows.Media.TransformGroup
				{
					Children =
					[
						new System.Windows.Media.RotateTransform(32),
						new System.Windows.Media.TranslateTransform(-6, 2),
						new System.Windows.Media.ScaleTransform(0.96, 1.04)
					]
				};
				break;
			case 4:
				alertButton.Background = CreateLateFeeStripedBrush(System.Windows.Media.Color.FromRgb(28, 28, 28), System.Windows.Media.Color.FromRgb(255, 202, 44));
				alertButton.BorderBrush = System.Windows.Media.Brushes.Red;
				alertButton.RenderTransform = new System.Windows.Media.TransformGroup
				{
					Children =
					[
						new System.Windows.Media.RotateTransform(-12),
						new System.Windows.Media.TranslateTransform(12, 5),
						new System.Windows.Media.ScaleTransform(1.04, 1.04)
					]
				};
				break;
			default:
				alertButton.Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(180, 30, 30));
				alertButton.BorderBrush = System.Windows.Media.Brushes.OrangeRed;
				alertButton.RenderTransform = new System.Windows.Media.RotateTransform(lateFeeAlertRotation);
				break;
		}
	}

	private void ResetLateFeeAlertButtonState(System.Windows.Controls.Button alertButton)
	{
		alertButton.Content = "Pay Your Late Fee";
		alertButton.Visibility = Visibility.Visible;
		alertButton.Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(90, 90, 90));
		alertButton.BorderBrush = System.Windows.Media.Brushes.DarkGray;
		alertButton.Foreground = System.Windows.Media.Brushes.White;
		alertButton.Width = 180;
		alertButton.Height = 32;
		alertButton.BorderThickness = new Thickness(1);
		alertButton.RenderTransform = new System.Windows.Media.RotateTransform(0);
		lateFeeAlertShaking = false;
		lateFeeAlertShakePhase = 0;
		lateFeeAlertColorHighContrast = false;
		lateFeeAlertRotation = 0;
	}


	private void LateFeeAlertPulseTimer_Tick(object? sender, EventArgs e)
	{
		if (!IsLateFeeReminderDue())
		{
			UpdateLateFeeAlertButton();
			return;
		}

		lateFeeAlertLastEffectUtc = DateTime.UtcNow;
		lateFeeAlertColorHighContrast = !lateFeeAlertColorHighContrast;
		lateFeeAlertRotation = lateFeeAlertRandom.Next(-30, 31);
		lateFeeAlertEffectIndex = lateFeeAlertRandom.Next(0, 6);
		lateFeeAlertShaking = lateFeeAlertEffectIndex == 5;
		lateFeeAlertShakePhase = lateFeeAlertRandom.Next(8, 18);

		var alertButton = GetLateFeeAlertButton();
		if (alertButton is not null)
		{
			ApplyLateFeeEffect(alertButton, lateFeeAlertEffectIndex);
		}
	}


	// Videotape Collectibles services and state
	private readonly CollectiblesStore collectiblesStore = new();
	private readonly BackRoomsService backRoomsService;
	private readonly TickerTapeService tickerTapeService = new();
	private BackRoomsState backRoomsState;
	private System.Windows.Threading.DispatcherTimer? gemTimer;
	private System.Windows.Media.Animation.Storyboard? tickerStoryboard;
	private List<CollectibleDefinition> availableCollectibles = [];

	private bool exitRequested;
	private VlcSession? currentSession;
	private CancellationTokenSource? sessionTrackCts;
	private string? trackedSeriesItemId;
	private bool canStartPlayback = true;

	private ObservableCollection<LibraryRoot> seriesRoots = [];
	private ObservableCollection<LibraryRoot> movieRoots = [];
	private ObservableCollection<LibraryRoot> seriesRootOptions = [];
	private ObservableCollection<LibraryRoot> movieRootOptions = [];
	private ObservableCollection<MediaItem> seriesItems = [];
	private ObservableCollection<MediaItem> movieItems = [];
	private ObservableCollection<MediaItem> seriesVisibleItems = [];
	private ObservableCollection<MediaItem> movieVisibleItems = [];
	private ObservableCollection<EpisodeDisplayEntry> selectedSeriesEpisodeEntries = [];
	private LibraryRoot? selectedSeriesRoot;
	private LibraryRoot? selectedMovieRoot;
	private MediaItem? selectedSeriesItem;
	private MediaItem? selectedMovieItem;
	private string statusText = "Ready.";
	private string vlcExecutablePath = string.Empty;
	private string vlcPathStatus = string.Empty;
	private AppThemeId currentThemeId = AppThemeId.Light;
	private readonly AppThemeId[] themeCycle =
	[
		AppThemeId.Light,
		AppThemeId.Dark,
		AppThemeId.Retro
	];
	private bool searchBoxesVisible = false;

	// Search properties
	private string seriesSearchText = string.Empty;
	private string movieSearchText = string.Empty;
	private string collectiblesSearchText = string.Empty;

	// Videotape Collectibles properties
	private ObservableCollection<Collectible> backRoomsCollectibles = [];
	private Collectible? selectedCollectible;
	private int backRoomsGems = 0;
	private string tickerTapeText = string.Empty;
	private bool tickerTapeVisible = true;
	private string collectiblesSourceStatusText = "Not checked yet.";
	private string tickerReviewsStatusText = "Not checked yet.";
	private System.Windows.Media.Brush collectiblesSourceStatusBrush = System.Windows.Media.Brushes.Gray;
	private System.Windows.Media.Brush tickerReviewsStatusBrush = System.Windows.Media.Brushes.Gray;

	// Theme properties
	private ObservableCollection<ThemeDefinition> availableThemesList = [];
	private ThemeDefinition? selectedTheme;
	public MainWindow()
	{
		InitializeComponent();
		Icon = IconFactory.CreateWindowIcon();

		baseAppState = stateStore.LoadOrCreate();
		profileDocument = profileStore.LoadOrCreate();
		var activeProfile = profileDocument.Profiles.FirstOrDefault(x =>
			string.Equals(x.Id, profileDocument.ActiveProfileId, StringComparison.OrdinalIgnoreCase));
		appState = profileStore.Apply(baseAppState, activeProfile);
		availableProfiles = new ObservableCollection<MediaProfile>(
			new[] { new MediaProfile { Id = "default", Name = profileDocument.DefaultProfileName } }.Concat(profileDocument.Profiles));
		selectedProfile = availableProfiles.FirstOrDefault(x => string.Equals(x.Id, profileDocument.ActiveProfileId, StringComparison.OrdinalIgnoreCase));
		vlcLocator = new VlcLocator(appState.Settings.VlcExecutablePath);
		vlcLauncher = new VlcLauncher(vlcLocator);
		trayIconImage = IconFactory.CreateTrayIcon();

		// Initialize Videotape Collectibles
		backRoomsState = collectiblesStore.LoadOrCreate();
		backRoomsService = new BackRoomsService(collectiblesStore);
		lateFeeAlertPulseTimer = new System.Windows.Threading.DispatcherTimer
		{
			Interval = TimeSpan.FromSeconds(5)
		};
		lateFeeAlertPulseTimer.Tick += LateFeeAlertPulseTimer_Tick;

		DataContext = this;

		// Load and apply theme from state
		var themeState = backRoomsState.ThemeState;
		var themeToApply = ThemeManager.GetThemeByName(themeState.CurrentThemeId);
		ApplyTheme(themeToApply.Id);

		LoadStateToUi();
		AutoConfigureVlcPath();
		InitializeBackRooms();

		trayIcon = new NotifyIcon
		{
			Icon = trayIconImage,
			Visible = true,
			Text = "Video Library System VLC",
			ContextMenuStrip = BuildTrayMenu()
		};
		trayIcon.DoubleClick += (_, _) => ShowFromTray();

		Loaded += async (_, _) => await RefreshAllAsync();
		Closing += OnClosing;
	}
	private void ApplyTheme(AppThemeId themeId)
	{
		currentThemeId = themeId;
		ThemeManager.ApplyAndUpdateState(themeId, backRoomsState.ThemeState);
		collectiblesStore.Save(backRoomsState);
		UpdateDarkModeToggleButtonIcon();
	}

	private void CycleTheme()
	{
		var currentIndex = Array.IndexOf(themeCycle, currentThemeId);
		var nextIndex = currentIndex < 0 ? 0 : (currentIndex + 1) % themeCycle.Length;
		ApplyTheme(themeCycle[nextIndex]);
	}

	private void UpdateDarkModeToggleButtonIcon()
	{
		if (DarkModeToggleButton == null)
		{
			return;
		}

		var currentTheme = ThemeManager.GetTheme(currentThemeId);
		var nextTheme = ThemeManager.GetTheme(ThemeManager.GetNextTheme(currentThemeId));
		DarkModeToggleButton.Content = currentTheme.IconGlyph;
		DarkModeToggleButton.ToolTip = $"Switch theme ({nextTheme.Name})";
	}

	private void ToggleDarkMode_Click(object sender, RoutedEventArgs e)
	{
		CycleTheme();
	}

	private void ThemeToggleButton_Click(object sender, RoutedEventArgs e)
	{
		// Toggle between current and previous theme
		var toggleThemeId = ThemeManager.GetToggleTheme(backRoomsState.ThemeState);
		ApplyTheme(toggleThemeId);

		// Update the selected theme in UI
		var toggleTheme = ThemeManager.GetTheme(toggleThemeId);
		SelectedTheme = toggleTheme;
	}

	private void ThemeDropdownButton_Click(object sender, RoutedEventArgs e)
	{
		// The popup will be controlled via XAML binding instead
		// Just ensure the UI reflects current selection
	}

	private void ThemeListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
	{
		if (sender is not System.Windows.Controls.ListBox listBox || listBox.SelectedItem is not ThemeDefinition theme)
		{
			return;
		}

		ApplyTheme(theme.Id);
		SelectedTheme = theme;
	}

	private void ThemeSelector_SelectionChanged(object sender, SelectionChangedEventArgs e)
	{
		if (sender is not System.Windows.Controls.ComboBox comboBox || comboBox.SelectedItem is not ThemeDefinition theme)
		{
			return;
		}

		ApplyTheme(theme.Id);
		SelectedTheme = theme;
	}

	private void ApplySelectedTheme_Click(object sender, RoutedEventArgs e)
	{
		if (SelectedTheme is not null)
		{
			ApplyTheme(SelectedTheme.Id); ;
		}
	}

	private void ToggleSearchBoxes_Click(object sender, RoutedEventArgs e)
	{
		SearchBoxesVisible = !SearchBoxesVisible;
	}

	public ObservableCollection<LibraryRoot> SeriesRoots
    {
        get => seriesRoots;
        set
        {
            SetField(ref seriesRoots, value);
            RefreshRootOptions();
        }
    }

    public ObservableCollection<LibraryRoot> MovieRoots
    {
        get => movieRoots;
        set
        {
            SetField(ref movieRoots, value);
            RefreshRootOptions();
        }
    }

    public ObservableCollection<LibraryRoot> SeriesRootOptions
    {
        get => seriesRootOptions;
        set => SetField(ref seriesRootOptions, value);
    }

    public ObservableCollection<LibraryRoot> MovieRootOptions
    {
        get => movieRootOptions;
        set => SetField(ref movieRootOptions, value);
    }

    public ObservableCollection<MediaItem> SeriesItems
    {
        get => seriesItems;
        set
        {
            SetField(ref seriesItems, value);
            RefreshVisibleItems();
        }
    }

    public ObservableCollection<MediaItem> MovieItems
    {
        get => movieItems;
        set
        {
            SetField(ref movieItems, value);
            RefreshVisibleItems();
        }
    }

    public ObservableCollection<MediaItem> SeriesVisibleItems
    {
        get => seriesVisibleItems;
        set => SetField(ref seriesVisibleItems, value);
    }

    public ObservableCollection<MediaItem> MovieVisibleItems
    {
        get => movieVisibleItems;
        set => SetField(ref movieVisibleItems, value);
    }

    public LibraryRoot? SelectedSeriesRoot
    {
        get => selectedSeriesRoot;
        set
        {
            if (SetField(ref selectedSeriesRoot, value))
            {
                RefreshVisibleItems();
            }
        }
    }

    public LibraryRoot? SelectedMovieRoot
    {
        get => selectedMovieRoot;
        set
        {
            if (SetField(ref selectedMovieRoot, value))
            {
                RefreshVisibleItems();
            }
        }
    }

    public MediaItem? SelectedSeriesItem
    {
        get => selectedSeriesItem;
        set
        {
            if (SetField(ref selectedSeriesItem, value))
            {
                RefreshSelectedSeriesEpisodeEntries();
            }
        }
    }

    public MediaItem? SelectedMovieItem
    {
        get => selectedMovieItem;
        set => SetField(ref selectedMovieItem, value);
    }

    public string StatusText
    {
        get => statusText;
        set => SetField(ref statusText, value);
    }

    public ObservableCollection<MediaProfile> AvailableProfiles
    {
        get => availableProfiles;
        set => SetField(ref availableProfiles, value);
    }

    public MediaProfile? SelectedProfile
    {
        get => selectedProfile;
        set => SetField(ref selectedProfile, value);
    }

    public MediaProfile? SelectedSettingsProfile
    {
        get => selectedSettingsProfile;
        set => SetField(ref selectedSettingsProfile, value);
    }

    public string VlcExecutablePath
    {
        get => vlcExecutablePath;
        set => SetField(ref vlcExecutablePath, value);
    }

    public string VlcPathStatus
    {
        get => vlcPathStatus;
        set => SetField(ref vlcPathStatus, value);
    }

    public bool CanStartPlayback
    {
        get => canStartPlayback;
        set => SetField(ref canStartPlayback, value);
    }

    public bool SearchBoxesVisible
    {
        get => searchBoxesVisible;
        set => SetField(ref searchBoxesVisible, value);
    }

    public ObservableCollection<EpisodeDisplayEntry> SelectedSeriesEpisodeEntries
    {
        get => selectedSeriesEpisodeEntries;
        set => SetField(ref selectedSeriesEpisodeEntries, value);
    }

    // Videotape Collectibles properties
    public ObservableCollection<Collectible> BackRoomsCollectibles
    {
        get => backRoomsCollectibles;
        set => SetField(ref backRoomsCollectibles, value);
    }

    public Collectible? SelectedCollectible
    {
        get => selectedCollectible;
        set => SetField(ref selectedCollectible, value);
    }

    public int BackRoomsGems
    {
        get => backRoomsGems;
        set
        {
            if (SetField(ref backRoomsGems, value))
            {
                // Save to state when gems change
                backRoomsState.Gems = value;
                collectiblesStore.Save(backRoomsState);
            }
        }
    }

    public string TickerTapeText
    {
        get => tickerTapeText;
        set
        {
            if (SetField(ref tickerTapeText, value))
            {
                // Restart animation when text changes
                Dispatcher.BeginInvoke(new Action(StartTickerAnimation), System.Windows.Threading.DispatcherPriority.Loaded);
            }
        }
    }

    public bool TickerTapeVisible
    {
        get => tickerTapeVisible;
        set
        {
            if (SetField(ref tickerTapeVisible, value))
            {
                // Start/stop animation when visibility changes
                if (value)
                {
                    Dispatcher.BeginInvoke(new Action(StartTickerAnimation), System.Windows.Threading.DispatcherPriority.Loaded);
                }
                else
                {
                    StopTickerAnimation();
                }
            }
        }
    }

    public string CollectiblesSourceStatusText
    {
        get => collectiblesSourceStatusText;
        set => SetField(ref collectiblesSourceStatusText, value);
    }

    public string TickerReviewsStatusText
    {
        get => tickerReviewsStatusText;
        set => SetField(ref tickerReviewsStatusText, value);
    }

    public System.Windows.Media.Brush CollectiblesSourceStatusBrush
    {
        get => collectiblesSourceStatusBrush;
        set => SetField(ref collectiblesSourceStatusBrush, value);
    }

    public System.Windows.Media.Brush TickerReviewsStatusBrush
    {
        get => tickerReviewsStatusBrush;
        set => SetField(ref tickerReviewsStatusBrush, value);
    }

    public ObservableCollection<ThemeDefinition> AvailableThemesList
    {
        get => availableThemesList;
        set => SetField(ref availableThemesList, value);
    }

    public ThemeDefinition? SelectedTheme
    {
        get => selectedTheme;
        set => SetField(ref selectedTheme, value);
    }

    public string SeriesSearchText
    {
        get => seriesSearchText;
        set
        {
            if (SetField(ref seriesSearchText, value))
            {
                RefreshVisibleItems();
            }
        }
    }

    public string MovieSearchText
    {
        get => movieSearchText;
        set
        {
            if (SetField(ref movieSearchText, value))
            {
                RefreshVisibleItems();
            }
        }
    }

    public string CollectiblesSearchText
    {
        get => collectiblesSearchText;
        set
        {
            if (SetField(ref collectiblesSearchText, value))
            {
                RefreshVisibleCollectibles();
            }
        }
    }

    public string? CollectiblesSourceUrl
    {
        get => appState.Settings.CollectiblesSourceUrl;
        set
        {
            if (appState.Settings.CollectiblesSourceUrl != value)
            {
                appState.Settings.CollectiblesSourceUrl = value;
                OnPropertyChanged();
            }
        }
    }

    public string? TickerReviewsUrl
    {
        get => appState.Settings.TickerReviewsUrl;
        set
        {
            if (appState.Settings.TickerReviewsUrl != value)
            {
                appState.Settings.TickerReviewsUrl = value;
                OnPropertyChanged();
            }
        }
    }

    public int LateFeeAlertAfterDays
    {
        get => appState.Settings.LateFeeAlertAfterDays;
        set
        {
            var normalized = Math.Max(1, value);
            if (appState.Settings.LateFeeAlertAfterDays != normalized)
            {
                appState.Settings.LateFeeAlertAfterDays = normalized;
                PersistActiveState();
                OnPropertyChanged();
                UpdateLateFeeAlertButton();
            }
        }
    }

    public DateTime? LastLateFeeClickUtc
    {
        get => appState.Settings.LastLateFeeClickUtc;
        set
        {
            if (appState.Settings.LastLateFeeClickUtc != value)
            {
                appState.Settings.LastLateFeeClickUtc = value;
                PersistActiveState();
                OnPropertyChanged();
                UpdateLateFeeAlertButton();
            }
        }
    }

    public string? LateFeeUrl
    {
        get => appState.Settings.LateFeeUrl;
        set
        {
            if (appState.Settings.LateFeeUrl != value)
            {
                appState.Settings.LateFeeUrl = value;
                OnPropertyChanged();
            }
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private ContextMenuStrip BuildTrayMenu()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Open", null, (_, _) => Dispatcher.Invoke(ShowFromTray));
        menu.Items.Add("Scan All", null, async (_, _) => await Dispatcher.InvokeAsync(RefreshAllAsync));
        menu.Items.Add("Exit", null, (_, _) =>
        {
            exitRequested = true;
            Dispatcher.Invoke(Close);
        });
        return menu;
    }

    private void LoadStateToUi()
    {
        SeriesRoots = new ObservableCollection<LibraryRoot>(appState.Settings.LibraryRoots.Where(x => x.Kind == LibraryRootKind.Series));
        MovieRoots = new ObservableCollection<LibraryRoot>(appState.Settings.LibraryRoots.Where(x => x.Kind == LibraryRootKind.Movies));
        SeriesItems = new ObservableCollection<MediaItem>(appState.MediaItems.Where(x => x.Kind == MediaKind.Series));
        MovieItems = new ObservableCollection<MediaItem>(appState.MediaItems.Where(x => x.Kind == MediaKind.Movie));
        AttachPersistenceHandlers(SeriesItems);
        AttachPersistenceHandlers(MovieItems);
        VlcExecutablePath = appState.Settings.VlcExecutablePath ?? string.Empty;
        VlcPathStatus = string.IsNullOrWhiteSpace(VlcExecutablePath)
            ? "VLC path not set yet."
            : $"Current VLC path: {VlcExecutablePath}";
        RefreshRootOptions();
        RefreshVisibleItems();
        RefreshSelectedSeriesEpisodeEntries();
        UpdateLateFeeAlertButton();
    }

    private System.Windows.Controls.Button? GetLateFeeAlertButton()
    {
        return FindName("LateFeeAlertButton") as System.Windows.Controls.Button;
    }

    private bool IsLateFeeReminderDue()
    {
        var lastClickUtc = appState.Settings.LastLateFeeClickUtc ?? DateTime.MinValue;
        var thresholdDays = Math.Max(1, appState.Settings.LateFeeAlertAfterDays);
        var cutoff = DateTime.UtcNow.Subtract(TimeSpan.FromDays(thresholdDays));
        return lastClickUtc <= cutoff;
    }

    private void UpdateLateFeeAlertButton()
    {
        var alertButton = GetLateFeeAlertButton();
        if (alertButton is null)
        {
            return;
        }

        var alertDue = IsLateFeeReminderDue();
        if (!alertDue)
        {
            ResetLateFeeAlertButtonState(alertButton);
            lateFeeAlertPulseTimer.Stop();
            return;
        }

        alertButton.Visibility = Visibility.Visible;
        if (!lateFeeAlertPulseTimer.IsEnabled)
        {
            lateFeeAlertPulseTimer.Start();
        }

        ApplyLateFeeEffect(alertButton, lateFeeAlertEffectIndex == 0 ? lateFeeAlertRandom.Next(0, 6) : lateFeeAlertEffectIndex);
    }


	private void RefreshRootOptions()
    {
        var seriesOptions = new ObservableCollection<LibraryRoot>
        {
            new() { Path = string.Empty, DisplayName = "All series", Kind = LibraryRootKind.Series }
        };
        foreach (var root in SeriesRoots)
        {
            seriesOptions.Add(root);
        }

        var movieOptions = new ObservableCollection<LibraryRoot>
        {
            new() { Path = string.Empty, DisplayName = "All movies", Kind = LibraryRootKind.Movies }
        };
        foreach (var root in MovieRoots)
        {
            movieOptions.Add(root);
        }

        SeriesRootOptions = seriesOptions;
        MovieRootOptions = movieOptions;

        var selectedSeriesPath = SelectedSeriesRoot?.Path;
        SelectedSeriesRoot = string.IsNullOrWhiteSpace(selectedSeriesPath)
            ? SeriesRootOptions.FirstOrDefault()
            : SeriesRootOptions.FirstOrDefault(root => string.Equals(root.Path, selectedSeriesPath, StringComparison.OrdinalIgnoreCase)) ?? SeriesRootOptions.FirstOrDefault();

        var selectedMoviePath = SelectedMovieRoot?.Path;
        SelectedMovieRoot = string.IsNullOrWhiteSpace(selectedMoviePath)
            ? MovieRootOptions.FirstOrDefault()
            : MovieRootOptions.FirstOrDefault(root => string.Equals(root.Path, selectedMoviePath, StringComparison.OrdinalIgnoreCase)) ?? MovieRootOptions.FirstOrDefault();
    }

    private void RefreshVisibleItems()
    {
        SeriesVisibleItems = new ObservableCollection<MediaItem>(SeriesItems
            .Where(item => IsVisibleForRoot(item, SelectedSeriesRoot) && MatchesSearchQuery(item.Title, SeriesSearchText)));

        MovieVisibleItems = new ObservableCollection<MediaItem>(MovieItems
            .Where(item => IsVisibleForRoot(item, SelectedMovieRoot) && MatchesSearchQuery(item.Title, MovieSearchText)));

        if (SelectedSeriesItem is not null && !SeriesVisibleItems.Contains(SelectedSeriesItem))
        {
            SelectedSeriesItem = SeriesVisibleItems.FirstOrDefault();
        }

        if (SelectedMovieItem is not null && !MovieVisibleItems.Contains(SelectedMovieItem))
        {
            SelectedMovieItem = MovieVisibleItems.FirstOrDefault();
        }
    }

    private static bool IsVisibleForRoot(MediaItem item, LibraryRoot? selectedRoot)
    {
        if (selectedRoot is null || string.IsNullOrWhiteSpace(selectedRoot.Path))
        {
            return true;
        }

        return string.Equals(item.RootPath, selectedRoot.Path, StringComparison.OrdinalIgnoreCase);
    }

    private static bool MatchesSearchQuery(string itemName, string searchQuery)
    {
        if (string.IsNullOrWhiteSpace(searchQuery))
        {
            return true;
        }

        // Convert both to lowercase for case-insensitive comparison
        var lowerName = itemName.ToLowerInvariant();
        var lowerQuery = searchQuery.ToLowerInvariant();

        // Split search query by spaces and treat each part as a required match (AND logic)
        var searchTerms = lowerQuery.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

        // All terms must be found in the name (as substrings)
        return searchTerms.All(term => lowerName.Contains(term));
    }

    private void RefreshVisibleCollectibles()
    {
        var allCollectibles = BuildCollectedDisplayList();
        var filtered = allCollectibles
            .Where(collectible => string.IsNullOrWhiteSpace(CollectiblesSearchText)
                || MatchesSearchQuery(collectible.Name, CollectiblesSearchText)
                || MatchesSearchQuery(collectible.Description, CollectiblesSearchText)
                || MatchesSearchQuery(collectible.Id, CollectiblesSearchText))
            .ToList();

        BackRoomsCollectibles = new ObservableCollection<Collectible>(filtered);

        if (SelectedCollectible is not null && !BackRoomsCollectibles.Contains(SelectedCollectible))
        {
            SelectedCollectible = BackRoomsCollectibles.FirstOrDefault();
        }
    }

    private List<Collectible> BuildCollectedDisplayList()
    {
        var displayList = new List<Collectible>();
        var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (availableCollectibles.Count == 0)
        {
            foreach (var grouped in backRoomsState.CollectedItems
                .GroupBy(item => GetCollectibleGroupKey(item), StringComparer.OrdinalIgnoreCase))
            {
                var representative = grouped.First();
                representative.IsCollected = true;
                representative.SetWonDates(grouped.Select(item => item.WonDateUtc));
                displayList.Add(representative);
            }

            return displayList;
        }

        foreach (var definition in availableCollectibles)
        {
            var key = GetCollectibleGroupKey(definition);
            if (seenKeys.Contains(key))
            {
                continue;
            }

            seenKeys.Add(key);

            var matchingCollected = backRoomsState.CollectedItems
                .Where(item => string.Equals(GetCollectibleGroupKey(item), key, StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (matchingCollected.Count > 0)
            {
                var representative = matchingCollected.First();
                representative.IsCollected = true;
                representative.SetWonDates(matchingCollected.Select(item => item.WonDateUtc));
                displayList.Add(representative);
                continue;
            }

            displayList.Add(CreateUncollectedCollectible(definition));
        }

        var extraCollected = backRoomsState.CollectedItems
            .Where(item => !availableCollectibles.Any(definition =>
                string.Equals(GetCollectibleGroupKey(definition), GetCollectibleGroupKey(item), StringComparison.OrdinalIgnoreCase)))
            .GroupBy(item => GetCollectibleGroupKey(item), StringComparer.OrdinalIgnoreCase)
            .ToList();

        foreach (var grouped in extraCollected)
        {
            var key = grouped.Key;
            if (seenKeys.Contains(key))
            {
                continue;
            }

            seenKeys.Add(key);

            var representative = grouped.First();
            representative.IsCollected = true;
            representative.SetWonDates(grouped.Select(item => item.WonDateUtc));
            displayList.Add(representative);
        }

        foreach (var collectible in displayList)
        {
            if (collectible.IsCollected && string.IsNullOrWhiteSpace(collectible.WonDatesText))
            {
                collectible.SetWonDates(new[] { collectible.WonDateUtc });
            }
        }

        return displayList;
    }

    private static string GetCollectibleGroupKey(Collectible collectible)
    {
        return !string.IsNullOrWhiteSpace(collectible.Id)
            ? collectible.Id
            : collectible.Name;
    }

    private static string GetCollectibleGroupKey(CollectibleDefinition definition)
    {
        return !string.IsNullOrWhiteSpace(definition.Id)
            ? definition.Id
            : definition.Name;
    }

    private static Collectible CreateUncollectedCollectible(CollectibleDefinition definition)
    {
        var placeholderPaths = new[]
        {
            "pack://application:,,,/Images/mascoss/BaseNoSas.jpg",
            "pack://application:,,,/Images/mascoss/mascost.jpg"
        };

        var placeholderIndex = Math.Abs(definition.Id.GetHashCode()) % placeholderPaths.Length;

        return new Collectible
        {
            Id = definition.Id,
            Name = "Uncollected",
            Description = $"You haven't collected {definition.Name} yet.",
            LocalImagePath = placeholderPaths[placeholderIndex],
            OriginalImageUrl = definition.ImageUrl,
            WonDateUtc = DateTime.MinValue,
            Rarity = "Unknown",
            IsCollected = false
        };
    }

    private void AutoConfigureVlcPath()
    {
        if (!string.IsNullOrWhiteSpace(VlcExecutablePath) && File.Exists(VlcExecutablePath))
        {
            vlcLocator.SetConfiguredPath(VlcExecutablePath);
            return;
        }

        var discovered = vlcLocator.Discover();
        if (discovered is null)
        {
            VlcPathStatus = "VLC was not found automatically. Use Settings to browse to vlc.exe.";
            return;
        }

        VlcExecutablePath = discovered;
        VlcPathStatus = $"Detected VLC at {discovered}";
        PersistVlcPath();
    }

    private void InitializeBackRooms()
    {
        // Load state
        BackRoomsGems = backRoomsState.Gems;
        BackRoomsCollectibles = new ObservableCollection<Collectible>(backRoomsState.CollectedItems);
        TickerTapeVisible = appState.Settings.TickerTapeEnabled;

        // Initialize themes
        AvailableThemesList = new ObservableCollection<ThemeDefinition>(ThemeManager.AvailableThemes);
        var currentTheme = ThemeManager.GetThemeByName(backRoomsState.ThemeState.CurrentThemeId);
        SelectedTheme = currentTheme;

        UpdateLateFeeAlertButton();

        // Set up gem timer (check every minute)
        gemTimer = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromMinutes(1)
        };
        gemTimer.Tick += GemTimer_Tick;
        gemTimer.Start();

        // Check for gem award immediately
        CheckAndAwardGem();

        // Set up ticker tape animation
        StartTickerAnimation();

        // Load collectibles and reviews asynchronously
        _ = LoadBackRoomsDataAsync();
    }

    private void GemTimer_Tick(object? sender, EventArgs e)
    {
        CheckAndAwardGem();
    }

    private void CheckAndAwardGem()
    {
        if (backRoomsService.TryAwardDailyGem(backRoomsState))
        {
            BackRoomsGems = backRoomsState.Gems;
            StatusText = "You earned a gem! 💎";
        }

        // Update next gem timer display
        var timeUntilNext = backRoomsService.GetTimeUntilNextGem(backRoomsState);
        if (NextGemTimerText != null)
        {
            NextGemTimerText.Text = $"Next gem in: {timeUntilNext.Hours:D2}:{timeUntilNext.Minutes:D2}:{timeUntilNext.Seconds:D2}";
        }
    }

    private void StartTickerAnimation()
    {
        if (TickerTextBlock == null || TickerCanvas == null || !TickerTapeVisible)
        {
            return;
        }

        // Stop any existing animation
        StopTickerAnimation();

        // Measure the text to calculate animation distance
        TickerTextBlock.Measure(new System.Windows.Size(double.PositiveInfinity, double.PositiveInfinity));
        var textWidth = TickerTextBlock.DesiredSize.Width;
        var canvasWidth = TickerCanvas.ActualWidth;

        if (canvasWidth <= 0 || textWidth <= 0)
        {
            return;
        }

        // Get the storyboard from resources
        tickerStoryboard = TickerTextBlock.Resources["TickerAnimation"] as System.Windows.Media.Animation.Storyboard;
        if (tickerStoryboard == null)
        {
            return;
        }

        // Configure animation: start from right edge, scroll past left edge
        var animation = tickerStoryboard.Children[0] as System.Windows.Media.Animation.DoubleAnimation;
        if (animation != null)
        {
            animation.From = canvasWidth;
            animation.To = -textWidth;

            // Calculate duration: ~60 pixels per second for smooth scrolling
            var totalDistance = canvasWidth + textWidth;
            var duration = TimeSpan.FromSeconds(totalDistance / 60.0);
            animation.Duration = new System.Windows.Duration(duration);
        }

        // Start the animation
        tickerStoryboard.Begin();
    }

    private void StopTickerAnimation()
    {
        tickerStoryboard?.Stop();
    }

    private async Task LoadBackRoomsDataAsync()
    {
        try
        {
            // Load collectibles definitions
            var collectiblesUrl = appState.Settings.CollectiblesSourceUrl;
            if (!string.IsNullOrEmpty(collectiblesUrl))
            {
                availableCollectibles = await backRoomsService.LoadCollectibleDefinitionsAsync(collectiblesUrl);
                if (AvailableCollectiblesText != null)
                {
                    AvailableCollectiblesText.Text = availableCollectibles.Count > 0
                        ? $"{availableCollectibles.Count} videotape collectibles available to win!"
                        : "No videotape collectibles configured. Set the URL in settings.";
                }
            }

            RefreshVisibleCollectibles();

            // Load ticker tape reviews
            var tickerUrl = appState.Settings.TickerReviewsUrl;
            if (!string.IsNullOrEmpty(tickerUrl))
            {
                var reviews = await tickerTapeService.LoadReviewsAsync(tickerUrl);
                TickerTapeText = tickerTapeService.FormatReviewsForDisplay(reviews);
            }
            else
            {
                TickerTapeText = "Welcome to the Video Rental Desk! Set up ticker tape reviews in settings.";
            }
        }
        catch (Exception ex)
        {
            StatusText = $"Error loading Videotape Collectibles data: {ex.Message}";
        }
    }

    private void ShowCollectibleResult(string title, string message, string? imagePath = null)
    {
        var dialog = new CollectibleResultDialog(title, message, imagePath)
        {
            Owner = this
        };
        dialog.ShowDialog();
    }

    private async void OpenLootCrate_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            // Debug: Show current state
            StatusText = $"Gems: {BackRoomsGems}, Videotape collectibles loaded: {availableCollectibles.Count}";
            System.Diagnostics.Debug.WriteLine($"[MainWindow] Opening videotape collectible. Gems: {BackRoomsGems}, Collectibles: {availableCollectibles.Count}");

            if (BackRoomsGems < 1)
            {
                ShowCollectibleResult("Not Enough Gems", "You need at least 1 gem to open a videotape collectible!");
                return;
            }

            if (availableCollectibles.Count == 0)
            {
                var msg = "No videotape collectibles are configured. Check your settings.\n\n";
                msg += $"Videotape Collectibles URL: {appState.Settings.CollectiblesSourceUrl ?? "(not set)"}\n";
                msg += "Make sure you've saved the URL in Settings and it points to a valid JSON file.";
                ShowCollectibleResult("No Videotape Collectibles", msg);
                return;
            }

            StatusText = "Opening videotape collectible...";
            var wonCollectible = await backRoomsService.OpenLootCrateAsync(backRoomsState, availableCollectibles);

            if (wonCollectible != null)
            {
                BackRoomsGems = backRoomsState.Gems;

                // Check if this collectible ID already exists in the collection
                var existingCollectible = backRoomsState.CollectedItems
                    .FirstOrDefault(c => string.Equals(c.Id, wonCollectible.Id, StringComparison.OrdinalIgnoreCase));

                if (existingCollectible != null)
                {
                    // Duplicate: add the won date to the existing collectible
                    System.Diagnostics.Debug.WriteLine($"[MainWindow] Duplicate won: {wonCollectible.Name}. Updating existing entry.");
                    var existingDates = new List<DateTime>();
                    if (!string.IsNullOrWhiteSpace(existingCollectible.WonDatesText))
                    {
                        // Parse existing dates (they're in format "Won: yyyy-MM-dd HH:mm UTC")
                        existingDates = existingCollectible.WonDatesText
                            .Split(new[] { Environment.NewLine }, StringSplitOptions.None)
                            .Select(line =>
                            {
                                const string datePrefix = "Won: ";
                                if (line.StartsWith(datePrefix))
                                {
                                    var dateStr = line.Substring(datePrefix.Length).Replace(" UTC", "");
                                    if (DateTime.TryParse(dateStr, out var date))
                                    {
                                        return date;
                                    }
                                }
                                return DateTime.MinValue;
                            })
                            .Where(d => d != DateTime.MinValue)
                            .ToList();
                    }

                    // Add the new won date
                    existingDates.Add(wonCollectible.WonDateUtc);

                    // Update the existing collectible with all won dates
                    existingCollectible.SetWonDates(existingDates);

                    // Refresh the display to reorder and show updates
                    RefreshVisibleCollectibles();

                    // Find the collectible in the display list and select it
                    var displayedCollectible = BackRoomsCollectibles
                        .FirstOrDefault(c => string.Equals(c.Id, wonCollectible.Id, StringComparison.OrdinalIgnoreCase));
                    if (displayedCollectible != null)
                    {
                        SelectedCollectible = displayedCollectible;
                    }

                    ShowCollectibleResult(
                        "Duplicate Videotape Collectible",
                        $"You already have {wonCollectible.Name}.\n\n{wonCollectible.Description}\n\nYour collection has been updated.",
                        wonCollectible.LocalImagePath);
                    StatusText = $"Opened videotape collectible and found duplicate: {wonCollectible.Name}";
                }
                else
                {
                    // New collectible: add it normally and refresh display
                    System.Diagnostics.Debug.WriteLine($"[MainWindow] New collectible: {wonCollectible.Name}");
                    RefreshVisibleCollectibles();

                    // Find and select the newly added collectible in the display
                    var displayedCollectible = BackRoomsCollectibles
                        .FirstOrDefault(c => string.Equals(c.Id, wonCollectible.Id, StringComparison.OrdinalIgnoreCase));
                    if (displayedCollectible != null)
                    {
                        SelectedCollectible = displayedCollectible;
                    }

                    ShowCollectibleResult(
                        "Videotape Collectible Opened!",
                        $"Congratulations! You won {wonCollectible.Name}.\n\n{wonCollectible.Description}",
                        wonCollectible.LocalImagePath);
                    StatusText = $"Opened videotape collectible and won: {wonCollectible.Name}";
                }

                System.Diagnostics.Debug.WriteLine($"[MainWindow] Successfully won: {wonCollectible.Name}");
            }
            else
            {
                System.Diagnostics.Debug.WriteLine("[MainWindow] OpenLootCrateAsync returned null");
                ShowCollectibleResult("Error Opening Collectible", "Failed to open the videotape collectible. Check the Output window for details.");
                StatusText = "Failed to open videotape collectible.";
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[MainWindow] Exception in OpenLootCrate_Click: {ex.Message}\n{ex.StackTrace}");
            ShowCollectibleResult("Error Opening Collectible", $"Could not open the videotape collectible: {ex.Message}\n\nCheck the Output window for details.");
            StatusText = $"Error: {ex.Message}";
        }
    }

    private void PayLateFee_Click(object sender, RoutedEventArgs e)
    {
        appState.Settings.LastLateFeeClickUtc = DateTime.UtcNow;
        LastLateFeeClickUtc = appState.Settings.LastLateFeeClickUtc;
        PersistActiveState();
        UpdateLateFeeAlertButton();

        var url = appState.Settings.LateFeeUrl ?? "https://www.google.com";
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = url,
                UseShellExecute = true
            });
            StatusText = "Redirected to pay late fee...";
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show($"Failed to open URL: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void BackRoomsSectionList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (BackRoomsSectionList == null || CollectiblesSection == null || LootCrateInfoSection == null)
        {
            return;
        }

        var selectedIndex = BackRoomsSectionList.SelectedIndex;

        CollectiblesSection.Visibility = selectedIndex == 0 ? Visibility.Visible : Visibility.Collapsed;
        ThemesSection.Visibility = selectedIndex == 1 ? Visibility.Visible : Visibility.Collapsed;
        LootCrateInfoSection.Visibility = selectedIndex == 2 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>
    /// Handles selection changes in the Collectibles grid.
    /// Automatically switches to the Collectibles section when a collectible is clicked.
    /// </summary>
    private void CollectiblesGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (e.AddedItems.Count > 0 && e.AddedItems[0] is Collectible collectible)
        {
            SelectCollectibleAndSwitchTab(collectible);
        }
    }

    /// <summary>
    /// Handles selection changes in the Themes grid.
    /// Automatically switches to the Themes section when a theme is clicked.
    /// </summary>
    private void ThemesGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (e.AddedItems.Count > 0 && e.AddedItems[0] is ThemeDefinition theme)
        {
            SelectThemeAndSwitchTab(theme);
        }
    }

    /// <summary>
    /// Switch to the Collectibles section and select the specified collectible.
    /// </summary>
    private void SelectCollectibleAndSwitchTab(Collectible collectible)
    {
        if (BackRoomsSectionList != null)
        {
            BackRoomsSectionList.SelectedIndex = 0; // Collectibles tab
        }
        SelectedCollectible = collectible;
    }

    /// <summary>
    /// Switch to the Themes section and select the specified theme.
    /// </summary>
    private void SelectThemeAndSwitchTab(ThemeDefinition theme)
    {
        if (BackRoomsSectionList != null)
        {
            BackRoomsSectionList.SelectedIndex = 1; // Themes tab
        }
        SelectedTheme = theme;
    }

    private void GemCountTextBox_LostFocus(object sender, RoutedEventArgs e)
    {
        // Parse gem count from text box (supports manual editing)
        if (int.TryParse(GemCountTextBox.Text, out var gemCount))
        {
            BackRoomsGems = Math.Max(0, gemCount);
        }
        else
        {
            // Reset to current value if invalid
            GemCountTextBox.Text = BackRoomsGems.ToString();
        }
    }

    private async void ReloadBackRoomsData_Click(object sender, RoutedEventArgs e)
    {
        StatusText = "Reloading Videotape Collectibles data...";
        await LoadBackRoomsDataAsync();
        StatusText = $"Reloaded! {availableCollectibles.Count} videotape collectibles available.";
    }

    private async Task RefreshAllAsync()
    {
        await RefreshSeriesAsync();
        await RefreshMoviesAsync();
    }

    private async Task RefreshSeriesAsync()
    {
        StatusText = "Scanning series roots...";
        var result = await Task.Run(() =>
        {
            var scan = mediaScanner.Scan(SeriesRoots.ToList(), SeriesItems.ToList().Concat(MovieItems.ToList()).ToList());
            artworkResolver.PopulateArtwork(scan.Items);
            return scan;
        });
        SeriesItems = new ObservableCollection<MediaItem>(result.Items.Where(x => x.Kind == MediaKind.Series));
        AttachPersistenceHandlers(SeriesItems);
        PersistState();
        StatusText = result.SkippedRoots.Count == 0
            ? $"Series scanned: {SeriesItems.Count}"
            : $"Series scanned: {SeriesItems.Count} (skipped {result.SkippedRoots.Count} inaccessible roots)";
    }

    private async Task RefreshMoviesAsync()
    {
        StatusText = "Scanning movie roots...";
        var result = await Task.Run(() =>
        {
            var scan = mediaScanner.Scan(MovieRoots.ToList(), SeriesItems.ToList().Concat(MovieItems.ToList()).ToList());
            artworkResolver.PopulateArtwork(scan.Items);
            return scan;
        });
        MovieItems = new ObservableCollection<MediaItem>(result.Items.Where(x => x.Kind == MediaKind.Movie));
        AttachPersistenceHandlers(MovieItems);
        PersistState();
        StatusText = result.SkippedRoots.Count == 0
            ? $"Movies scanned: {MovieItems.Count}"
            : $"Movies scanned: {MovieItems.Count} (skipped {result.SkippedRoots.Count} inaccessible roots)";
    }

    private void PersistState()
    {
        appState.Settings.LibraryRoots = SeriesRoots.Concat(MovieRoots).ToList();
        appState.MediaItems = SeriesItems.Concat(MovieItems).ToList();
        PersistActiveState();
    }

    private void PersistActiveState()
    {
        if (string.Equals(profileDocument.ActiveProfileId, "default", StringComparison.OrdinalIgnoreCase))
        {
            stateStore.Save(appState);
            baseAppState = stateStore.LoadOrCreate();
            return;
        }

        var profile = profileDocument.Profiles.FirstOrDefault(x =>
            string.Equals(x.Id, profileDocument.ActiveProfileId, StringComparison.OrdinalIgnoreCase));
        if (profile is null)
        {
            return;
        }

        profileStore.Capture(baseAppState, appState, profile);
        profileStore.Save(profileDocument);
    }

    private void SwitchProfile(string profileId)
    {
        profileDocument.ActiveProfileId = string.IsNullOrWhiteSpace(profileId) ? "default" : profileId;
        profileStore.Save(profileDocument);

        var profile = string.Equals(profileId, "default", StringComparison.OrdinalIgnoreCase)
            ? null
            : profileDocument.Profiles.FirstOrDefault(x => string.Equals(x.Id, profileId, StringComparison.OrdinalIgnoreCase));
        appState = profileStore.Apply(baseAppState, profile);
        selectedProfile = availableProfiles.FirstOrDefault(x =>
            string.Equals(x.Id, profileDocument.ActiveProfileId, StringComparison.OrdinalIgnoreCase));
        vlcLocator.SetConfiguredPath(appState.Settings.VlcExecutablePath);
        LoadStateToUi();
        StatusText = profile is null ? "Switched to Default profile." : $"Switched to {profile.Name} profile.";
    }

    private void ProfileSelector_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (e.AddedItems.Count > 0 && e.AddedItems[0] is MediaProfile profile)
        {
            SwitchProfile(profile.Id);
        }
    }

    private void AddProfile_Click(object sender, RoutedEventArgs e)
    {
        var number = profileDocument.Profiles.Count + 1;
        var dialog = new ProfileNameDialog(
            "Add Profile",
            "Enter a name for the new profile:",
            $"Profile {number}")
        {
            Owner = this
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        var profile = new MediaProfile
        {
            Id = Guid.NewGuid().ToString("N"),
            Name = dialog.ProfileName,
            Playback = null
        };
        profileDocument.Profiles.Add(profile);
        profileStore.Save(profileDocument);
        availableProfiles.Add(profile);
        profileDocument.ActiveProfileId = profile.Id;
        profileStore.Save(profileDocument);
        SwitchProfile(profile.Id);
    }

    private void RenameProfile_Click(object sender, RoutedEventArgs e)
    {
        if (selectedSettingsProfile is null)
        {
            return;
        }

        var isDefault = string.Equals(selectedSettingsProfile.Id, "default", StringComparison.OrdinalIgnoreCase);
        var dialog = new ProfileNameDialog(
            "Rename Profile",
            "Enter a new name for this profile:",
            selectedSettingsProfile.Name)
        {
            Owner = this
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        selectedSettingsProfile.Name = dialog.ProfileName;
        if (isDefault)
        {
            profileDocument.DefaultProfileName = dialog.ProfileName;
        }
        profileStore.Save(profileDocument);

        OnPropertyChanged(nameof(AvailableProfiles));
        StatusText = $"Profile renamed to {dialog.ProfileName}.";
    }

    private void DeleteProfile_Click(object sender, RoutedEventArgs e)
    {
        if (selectedSettingsProfile is null || string.Equals(selectedSettingsProfile.Id, "default", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var deletingActive = string.Equals(profileDocument.ActiveProfileId, selectedSettingsProfile.Id, StringComparison.OrdinalIgnoreCase);
        profileDocument.Profiles.RemoveAll(x => string.Equals(x.Id, selectedSettingsProfile.Id, StringComparison.OrdinalIgnoreCase));
        availableProfiles.Remove(selectedSettingsProfile);
        if (deletingActive)
        {
            profileDocument.ActiveProfileId = "default";
        }
        profileStore.Save(profileDocument);
        if (deletingActive)
        {
            SwitchProfile("default");
        }
    }

    private void OpenProfileFolder_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(AppPaths.BaseFolder);
            Process.Start(new ProcessStartInfo
            {
                FileName = AppPaths.BaseFolder,
                UseShellExecute = true,
                Verb = "open"
            });
            StatusText = $"Opened profile folder: {AppPaths.BaseFolder}";
        }
        catch (Exception ex)
        {
            StatusText = $"Could not open profile folder: {ex.Message}";
            System.Windows.MessageBox.Show(
                $"Could not open the profile folder.\n\n{AppPaths.BaseFolder}",
                "Open Profile Folder",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void BackupProfileFolder_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(AppPaths.BaseFolder);

            var backupRoot = Path.Combine(AppPaths.BaseFolder, "backups");
            Directory.CreateDirectory(backupRoot);

            var timestamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");
            var backupFolder = Path.Combine(backupRoot, $"profile-backup-{timestamp}");
            Directory.CreateDirectory(backupFolder);

            var filesToBackup = new[]
            {
                AppPaths.ProfilesFile,
                AppPaths.StateFile,
                AppPaths.BackRoomsStateFile
            };

            var createdFiles = 0;
            foreach (var sourceFile in filesToBackup.Where(File.Exists))
            {
                var destinationPath = Path.Combine(backupFolder, Path.GetFileName(sourceFile));
                File.Copy(sourceFile, destinationPath, overwrite: true);
                createdFiles++;
            }

            if (createdFiles == 0)
            {
                File.WriteAllText(
                    Path.Combine(backupFolder, "README.txt"),
                    "No JSON profile data was present when this backup was created.");
            }

            Process.Start(new ProcessStartInfo
            {
                FileName = backupFolder,
                UseShellExecute = true,
                Verb = "open"
            });

            StatusText = createdFiles > 0
                ? $"Backup created in {backupFolder}."
                : $"Backup folder created in {backupFolder}.";
        }
        catch (Exception ex)
        {
            StatusText = $"Could not create profile backup: {ex.Message}";
            System.Windows.MessageBox.Show(
                $"Could not create a profile backup.\n\n{ex.Message}",
                "Backup Profile Folder",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (exitRequested)
        {
            trayIcon.Visible = false;
            trayIcon.Dispose();
            trayIconImage.Dispose();
            currentSession?.Dispose();
            gemTimer?.Stop();
            StopTickerAnimation();
            PersistState();
            return;
        }

        e.Cancel = true;
        Hide();
        trayIcon.ShowBalloonTip(1000, "Video Library System VLC", "Still running in the tray.", ToolTipIcon.Info);
    }

    private void ShowFromTray()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }

    private void AddSeriesRoot_Click(object sender, RoutedEventArgs e) => AddRoot(LibraryRootKind.Series);
    private void AddMovieRoot_Click(object sender, RoutedEventArgs e) => AddRoot(LibraryRootKind.Movies);

    private void AddRoot(LibraryRootKind kind)
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = kind == LibraryRootKind.Series ? "Choose a series root folder" : "Choose a movie root folder"
        };

        if (dialog.ShowDialog() != System.Windows.Forms.DialogResult.OK)
        {
            return;
        }

        var collection = kind == LibraryRootKind.Series ? SeriesRoots : MovieRoots;
        if (collection.Any(root => string.Equals(root.Path, dialog.SelectedPath, StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        collection.Add(new LibraryRoot
        {
            Path = dialog.SelectedPath,
            DisplayName = Path.GetFileName(dialog.SelectedPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)),
            Kind = kind
        });

        RefreshRootOptions();
        PersistState();
    }

    private void BrowseVlcPath_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "vlc.exe|vlc.exe|Executable Files|*.exe|All Files|*.*",
            FileName = "vlc.exe"
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        VlcExecutablePath = dialog.FileName;
        VlcPathStatus = $"Selected {dialog.FileName}";
    }

    private void DetectVlcPath_Click(object sender, RoutedEventArgs e)
    {
        var discovered = vlcLocator.Discover();
        if (discovered is null)
        {
            VlcPathStatus = "VLC still could not be found automatically.";
            return;
        }

        VlcExecutablePath = discovered;
        VlcPathStatus = $"Detected VLC at {discovered}";
    }

    private void SaveVlcPath_Click(object sender, RoutedEventArgs e)
    {
        PersistVlcPath();
    }

    private void PersistVlcPath()
    {
        var path = VlcExecutablePath.Trim();
        appState.Settings.VlcExecutablePath = string.IsNullOrWhiteSpace(path) ? null : path;
        vlcLocator.SetConfiguredPath(appState.Settings.VlcExecutablePath);
        PersistActiveState();
        VlcPathStatus = string.IsNullOrWhiteSpace(appState.Settings.VlcExecutablePath)
            ? "VLC path cleared."
            : $"Saved VLC path: {appState.Settings.VlcExecutablePath}";
    }

    private void TickerTapeToggle_Click(object sender, RoutedEventArgs e)
    {
        appState.Settings.TickerTapeEnabled = TickerTapeVisible;
        PersistActiveState();
        StatusText = TickerTapeVisible ? "Ticker tape enabled." : "Ticker tape disabled.";
    }

    private async void SaveCollectiblesUrl_Click(object sender, RoutedEventArgs e)
    {
        PersistActiveState();

        var validation = await backRoomsService.ValidateCollectiblesSourceAsync(CollectiblesSourceUrl);
        ApplyJsonSourceStatus(validation, isCollectibles: true);

        if (!string.IsNullOrEmpty(CollectiblesSourceUrl))
        {
            availableCollectibles = await backRoomsService.LoadCollectibleDefinitionsAsync(CollectiblesSourceUrl);
            if (AvailableCollectiblesText != null)
            {
                AvailableCollectiblesText.Text = availableCollectibles.Count > 0
                    ? $"{availableCollectibles.Count} videotape collectibles available to win!"
                    : "No videotape collectibles found at URL.";
            }
            StatusText = validation.Message;
            RefreshVisibleCollectibles();
        }
    }

    private async void SaveTickerReviewsUrl_Click(object sender, RoutedEventArgs e)
    {
        PersistActiveState();

        var validation = await tickerTapeService.ValidateReviewsSourceAsync(TickerReviewsUrl);
        ApplyJsonSourceStatus(validation, isCollectibles: false);

        if (!string.IsNullOrEmpty(TickerReviewsUrl))
        {
            var reviews = await tickerTapeService.LoadReviewsAsync(TickerReviewsUrl);
            TickerTapeText = tickerTapeService.FormatReviewsForDisplay(reviews);
            StatusText = validation.Message;
        }
    }

    private void ApplyJsonSourceStatus(BackRoomsService.JsonSourceValidationResult validation, bool isCollectibles)
    {
        var brush = validation.Status switch
        {
            BackRoomsService.JsonSourceStatus.Success => System.Windows.Media.Brushes.Green,
            BackRoomsService.JsonSourceStatus.DefaultFallback => System.Windows.Media.Brushes.Goldenrod,
            BackRoomsService.JsonSourceStatus.EmbeddedFallback => System.Windows.Media.Brushes.DarkOrange,
            _ => System.Windows.Media.Brushes.Red
        };

        if (isCollectibles)
        {
            CollectiblesSourceStatusBrush = brush;
            CollectiblesSourceStatusText = validation.Message;
        }
        else
        {
            TickerReviewsStatusBrush = brush;
            TickerReviewsStatusText = validation.Message;
        }
    }

    private void ApplyJsonSourceStatus(TickerTapeService.JsonSourceValidationResult validation, bool isCollectibles)
    {
        var brush = validation.Status switch
        {
            TickerTapeService.JsonSourceStatus.Success => System.Windows.Media.Brushes.Green,
            TickerTapeService.JsonSourceStatus.DefaultFallback => System.Windows.Media.Brushes.Goldenrod,
            TickerTapeService.JsonSourceStatus.EmbeddedFallback => System.Windows.Media.Brushes.DarkOrange,
            _ => System.Windows.Media.Brushes.Red
        };

        if (isCollectibles)
        {
            CollectiblesSourceStatusBrush = brush;
            CollectiblesSourceStatusText = validation.Message;
        }
        else
        {
            TickerReviewsStatusBrush = brush;
            TickerReviewsStatusText = validation.Message;
        }
    }

    private void SaveLateFeeUrl_Click(object sender, RoutedEventArgs e)
    {
        PersistActiveState();
        StatusText = "Late fee URL saved.";
    }

    private void RemoveSeriesRoot_Click(object sender, RoutedEventArgs e) => RemoveRoot(SeriesRoots, SelectedSeriesRoot);
    private void RemoveMovieRoot_Click(object sender, RoutedEventArgs e) => RemoveRoot(MovieRoots, SelectedMovieRoot);

    private void RemoveRoot(ObservableCollection<LibraryRoot> collection, LibraryRoot? selected)
    {
        if (selected is null || string.IsNullOrWhiteSpace(selected.Path))
        {
            return;
        }

        collection.Remove(selected);

        SeriesItems = new ObservableCollection<MediaItem>(SeriesItems.Where(item => !string.Equals(item.RootPath, selected.Path, StringComparison.OrdinalIgnoreCase)));
        MovieItems = new ObservableCollection<MediaItem>(MovieItems.Where(item => !string.Equals(item.RootPath, selected.Path, StringComparison.OrdinalIgnoreCase)));
        if (string.Equals(selected.Path, SelectedSeriesRoot?.Path, StringComparison.OrdinalIgnoreCase))
        {
            SelectedSeriesRoot = SeriesRootOptions.FirstOrDefault();
        }

        if (string.Equals(selected.Path, SelectedMovieRoot?.Path, StringComparison.OrdinalIgnoreCase))
        {
            SelectedMovieRoot = MovieRootOptions.FirstOrDefault();
        }

        RefreshRootOptions();
        RefreshVisibleItems();
        PersistState();
    }

    private async void ScanSeries_Click(object sender, RoutedEventArgs e) => await RefreshSeriesAsync();
    private async void ScanMovies_Click(object sender, RoutedEventArgs e) => await RefreshMoviesAsync();

    private async void PlayMovie_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.DataContext is MediaItem item)
        {
            await PlayItemAsync(item, null);
        }
    }

    private async void PlaySelectedMovie_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedMovieItem is not null)
        {
            await PlayItemAsync(SelectedMovieItem, null);
        }
    }

    private async void PlaySeriesPlaylist_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.DataContext is MediaItem item)
        {
            await PlayItemAsync(item, null);
        }
    }

    private async void ResumeSeriesPlaylist_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.DataContext is MediaItem item)
        {
            await PlaySeriesFromResumePointAsync(item);
        }
    }

    private async void PlaySelectedSeriesPlaylist_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedSeriesItem is not null)
        {
            await PlayItemAsync(SelectedSeriesItem, null);
        }
    }

    private async void ResumeSelectedSeriesPlaylist_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedSeriesItem is not null)
        {
            await PlaySeriesFromResumePointAsync(SelectedSeriesItem);
        }
    }

    private async void PlaySelectedSeriesEpisode_Click(object sender, RoutedEventArgs e)
    {
        await PlaySelectedSeriesEpisodeAsync();
    }

    private async void SeriesEpisodeList_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        await PlaySelectedSeriesEpisodeAsync();
    }

    private async Task PlaySelectedSeriesEpisodeAsync()
    {
        if (SelectedSeriesItem is null)
        {
            return;
        }

        if (SeriesEpisodeList.SelectedItem is not EpisodeDisplayEntry selectedEpisode || string.IsNullOrWhiteSpace(selectedEpisode.FilePath))
        {
            return;
        }

        await PlayItemAsync(SelectedSeriesItem, selectedEpisode.FilePath);
    }

    private void SetSelectedSeriesArtwork_Click(object sender, RoutedEventArgs e) => SetArtwork(SelectedSeriesItem);
    private void SetSelectedMovieArtwork_Click(object sender, RoutedEventArgs e) => SetArtwork(SelectedMovieItem);

    private void SetArtwork(MediaItem? item)
    {
        if (item is null)
        {
            return;
        }

        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "Image Files|*.png;*.jpg;*.jpeg;*.bmp;*.gif|All Files|*.*"
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        item.ArtworkPath = dialog.FileName;
        PersistState();
    }

    private async Task PlayItemAsync(
        MediaItem item,
        string? explicitEpisodePath,
        IReadOnlyList<string>? playlistOverride = null,
        string? overridePlayedPath = null)
    {
        if (!CanStartPlayback)
        {
            return;
        }

        if (!EnsureVlcPathAvailable())
        {
            return;
        }

        CanStartPlayback = false;
        sessionTrackCts?.Cancel();
        sessionTrackCts?.Dispose();
        sessionTrackCts = null;
        trackedSeriesItemId = null;
        currentSession?.Dispose();

        var launchSucceeded = false;
        try
        {
            var snapshot = appState.Playback;
            currentSession = await vlcLauncher.LaunchAsync(item, snapshot, explicitEpisodePath, playlistOverride);
            var playedFilePath = overridePlayedPath ?? ResolvePlayedPath(item, explicitEpisodePath);
            appState.Playback.LastItemId = item.Id;
            appState.Playback.LastFilePath = playedFilePath;
            appState.Playback.LastStartedUtc = DateTime.UtcNow;
            appState.Playback.LastKnownTimeSeconds = null;
            UpdateRecentSeriesPlays(item, playedFilePath);
            PersistActiveState();
            RefreshSelectedSeriesEpisodeEntries();
            if (currentSession is not null)
            {
                sessionTrackCts = new CancellationTokenSource();
                if (item.Kind == MediaKind.Series)
                {
                    trackedSeriesItemId = item.Id;
                    _ = TrackSeriesPlaybackFromVlcAsync(currentSession, item.Id, sessionTrackCts.Token);
                }
                else
                {
                    _ = TrackMoviePlaybackFromVlcAsync(currentSession, item.Id, sessionTrackCts.Token);
                }
            }
            StatusText = $"Playing {item.Title}";
            launchSucceeded = true;
            _ = ReleasePlaybackGuardAsync();
        }
        catch (InvalidOperationException)
        {
            VlcPathStatus = "VLC could not be launched. Check the path in Settings.";
            StatusText = "Playback failed.";
        }
        finally
        {
            if (!launchSucceeded)
            {
                CanStartPlayback = true;
            }
        }
    }

    private async Task PlaySeriesFromResumePointAsync(MediaItem item)
    {
        if (item.Kind != MediaKind.Series || item.PlaylistPaths.Count == 0)
        {
            return;
        }

        var lastPlayedPath = appState.Playback.RecentSeriesPlays
            .Where(x => string.Equals(x.SeriesItemId, item.Id, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(x => x.PlayedUtc)
            .Select(x => x.EpisodePath)
            .FirstOrDefault();

        var startIndex = item.PlaylistPaths.FindIndex(path => string.Equals(path, lastPlayedPath, StringComparison.OrdinalIgnoreCase));

		if(startIndex < 0)
		{
			startIndex = 0;
		}

        var resumePlaylist = item.PlaylistPaths.Skip(startIndex).ToList();
        if (resumePlaylist.Count == 0)
        {
            return;
        }

        await PlayItemAsync(item, null, resumePlaylist, resumePlaylist[0]);
    }

    private bool EnsureVlcPathAvailable()
    {
        if (!string.IsNullOrWhiteSpace(VlcExecutablePath) && File.Exists(VlcExecutablePath))
        {
            vlcLocator.SetConfiguredPath(VlcExecutablePath);
            return true;
        }

        var discovered = vlcLocator.Discover();
        if (discovered is not null)
        {
            VlcExecutablePath = discovered;
            PersistVlcPath();
            return true;
        }

        VlcPathStatus = "VLC was not found. Use Settings to browse to vlc.exe.";
        StatusText = "Playback requires VLC.";
        MediaTabs.SelectedIndex = 2;
        return false;
    }

    private async Task ReleasePlaybackGuardAsync()
    {
        try
        {
            await Task.Delay(2000);
        }
        finally
        {
            CanStartPlayback = true;
        }
    }

    private void AttachPersistenceHandlers(IEnumerable<MediaItem> items)
    {
        foreach (var item in items)
        {
            item.PropertyChanged -= MediaItemOnPropertyChanged;
            item.PropertyChanged += MediaItemOnPropertyChanged;
        }
    }

    private void MediaItemOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is MediaItem && (e.PropertyName == nameof(MediaItem.Title) || e.PropertyName == nameof(MediaItem.ArtworkPath)))
        {
            PersistState();
        }
    }

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? name = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    private string ResolvePlayedPath(MediaItem item, string? explicitEpisodePath)
    {
        if (!string.IsNullOrWhiteSpace(explicitEpisodePath))
        {
            return explicitEpisodePath;
        }

        if (item.Kind == MediaKind.Series && item.PlaylistPaths.Count > 0)
        {
            return item.PlaylistPaths[0];
        }

        return item.PrimaryPath;
    }

    private async Task TrackSeriesPlaybackFromVlcAsync(VlcSession session, string seriesItemId, CancellationToken cancellationToken)
    {
        VlcRcClient? rcClient = null;
        var rcConnectionAttempted = false;
        var lastPositionPollTicks = 0L;
        const long pollIntervalTicks = 10 * TimeSpan.TicksPerSecond; // 30 seconds

        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(1200, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            // Try to connect to RC interface once
            if (!rcConnectionAttempted)
            {
                rcConnectionAttempted = true;
                rcClient = await session.GetRcClientAsync(cancellationToken);
            }

            // Poll VLC for current playback position every 30 seconds
            if (rcClient is not null && DateTime.UtcNow.Ticks - lastPositionPollTicks >= pollIntervalTicks)
            {
                lastPositionPollTicks = DateTime.UtcNow.Ticks;
                var currentSeconds = await rcClient.GetCurrentTimeSecondsAsync(cancellationToken);

                if (currentSeconds.HasValue && currentSeconds.Value > 0)
                {
                    await Dispatcher.InvokeAsync(() =>
                    {
                        if (string.Equals(appState.Playback.LastItemId, seriesItemId, StringComparison.OrdinalIgnoreCase))
                        {
                            appState.Playback.LastKnownTimeSeconds = currentSeconds.Value;
                            PersistActiveState();
                        }
                    });
                }
            }

            if (!session.TryGetWindowTitle(out var title))
            {
                continue;
            }

            var matchedPath = MatchWindowTitleToEpisodePath(seriesItemId, title);
            if (string.IsNullOrWhiteSpace(matchedPath))
            {
                continue;
            }

            var alreadyCurrent =
                string.Equals(appState.Playback.LastItemId, seriesItemId, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(appState.Playback.LastFilePath, matchedPath, StringComparison.OrdinalIgnoreCase);

            if (alreadyCurrent)
            {
                continue;
            }

            await Dispatcher.InvokeAsync(() =>
            {
                if (!string.Equals(trackedSeriesItemId, seriesItemId, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                var seriesItem = SeriesItems.FirstOrDefault(x => string.Equals(x.Id, seriesItemId, StringComparison.OrdinalIgnoreCase));
                if (seriesItem is null)
                {
                    return;
                }

                appState.Playback.LastItemId = seriesItemId;
                appState.Playback.LastFilePath = matchedPath;
                appState.Playback.LastStartedUtc = DateTime.UtcNow;
                appState.Playback.LastKnownTimeSeconds = null;
                UpdateRecentSeriesPlays(seriesItem, matchedPath);
                PersistActiveState();
                if (SelectedSeriesItem is not null && string.Equals(SelectedSeriesItem.Id, seriesItemId, StringComparison.OrdinalIgnoreCase))
                {
                    RefreshSelectedSeriesEpisodeEntries();
                }
            });
        }
    }

    private async Task TrackMoviePlaybackFromVlcAsync(VlcSession session, string itemId, CancellationToken cancellationToken)
    {
        VlcRcClient? rcClient = null;
        var rcConnectionAttempted = false;
        var lastPositionPollTicks = 0L;
        const long pollIntervalTicks = 30 * TimeSpan.TicksPerSecond; // 30 seconds

        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(1200, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            // Try to connect to RC interface once
            if (!rcConnectionAttempted)
            {
                rcConnectionAttempted = true;
                rcClient = await session.GetRcClientAsync(cancellationToken);
            }

            // Poll VLC for current playback position every 30 seconds
            if (rcClient is not null && DateTime.UtcNow.Ticks - lastPositionPollTicks >= pollIntervalTicks)
            {
                lastPositionPollTicks = DateTime.UtcNow.Ticks;
                var currentSeconds = await rcClient.GetCurrentTimeSecondsAsync(cancellationToken);

                if (currentSeconds.HasValue && currentSeconds.Value > 0)
                {
                    await Dispatcher.InvokeAsync(() =>
                    {
                        if (string.Equals(appState.Playback.LastItemId, itemId, StringComparison.OrdinalIgnoreCase))
                        {
                            appState.Playback.LastKnownTimeSeconds = currentSeconds.Value;
                            PersistActiveState();
                        }
                    });
                }
            }
        }
    }

    private string? MatchWindowTitleToEpisodePath(string seriesItemId, string windowTitle)
    {
        var seriesItem = SeriesItems.FirstOrDefault(x => string.Equals(x.Id, seriesItemId, StringComparison.OrdinalIgnoreCase));
        if (seriesItem is null || seriesItem.PlaylistPaths.Count == 0)
        {
            return null;
        }

        var normalizedTitle = NormalizeVlcWindowTitle(windowTitle);
        if (string.IsNullOrWhiteSpace(normalizedTitle))
        {
            return null;
        }

        var normalizedTitleToken = NormalizeMatchToken(normalizedTitle);

        foreach (var path in seriesItem.PlaylistPaths)
        {
            var leaf = Path.GetFileName(path);
            var leafNoExt = Path.GetFileNameWithoutExtension(path);
            if (string.Equals(normalizedTitle, leaf, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(normalizedTitle, leafNoExt, StringComparison.OrdinalIgnoreCase) ||
                normalizedTitle.Contains(leafNoExt, StringComparison.OrdinalIgnoreCase))
            {
                return path;
            }

            var normalizedLeafToken = NormalizeMatchToken(leafNoExt);
            if (normalizedLeafToken.Length >= 5 &&
                (normalizedTitleToken.Contains(normalizedLeafToken, StringComparison.Ordinal) ||
                 normalizedLeafToken.Contains(normalizedTitleToken, StringComparison.Ordinal)))
            {
                return path;
            }
        }

        return null;
    }

    private static string NormalizeVlcWindowTitle(string windowTitle)
    {
        var normalized = windowTitle.Trim();
        var markerIndex = normalized.IndexOf("VLC media player", StringComparison.OrdinalIgnoreCase);
        if (markerIndex < 0)
        {
            return normalized;
        }

        normalized = normalized[..markerIndex].Trim();
        normalized = normalized.TrimEnd('-', '–', '—', '|');
        return normalized.Trim();
    }

    private static string NormalizeMatchToken(string text)
    {
        var chars = text.Where(char.IsLetterOrDigit)
            .Select(char.ToLowerInvariant)
            .ToArray();
        return new string(chars);
    }

    private void UpdateRecentSeriesPlays(MediaItem item, string playedFilePath)
    {
        if (item.Kind != MediaKind.Series || string.IsNullOrWhiteSpace(item.Id) || string.IsNullOrWhiteSpace(playedFilePath))
        {
            return;
        }

        var snapshot = appState.Playback;
        snapshot.RecentSeriesPlays.RemoveAll(x =>
            string.Equals(x.SeriesItemId, item.Id, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(x.EpisodePath, playedFilePath, StringComparison.OrdinalIgnoreCase));

        snapshot.RecentSeriesPlays.Insert(0, new RecentSeriesPlay
        {
            SeriesItemId = item.Id,
            EpisodePath = playedFilePath,
            PlayedUtc = DateTime.UtcNow
        });

        var keepForSeries = snapshot.RecentSeriesPlays
            .Where(x => string.Equals(x.SeriesItemId, item.Id, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(x => x.PlayedUtc)
            .Take(3)
            .Select(x => x.EpisodePath)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        snapshot.RecentSeriesPlays.RemoveAll(x =>
            string.Equals(x.SeriesItemId, item.Id, StringComparison.OrdinalIgnoreCase) &&
            !keepForSeries.Contains(x.EpisodePath));
    }

    private void RefreshSelectedSeriesEpisodeEntries()
    {
        if (SelectedSeriesItem is null)
        {
            SelectedSeriesEpisodeEntries = [];
            return;
        }

        var markerLookup = BuildEpisodeMarkerRankLookup(SelectedSeriesItem.Id);
        SelectedSeriesEpisodeEntries = new ObservableCollection<EpisodeDisplayEntry>(
            SelectedSeriesItem.PlaylistPaths.Select(path =>
            {
                markerLookup.TryGetValue(path, out var rank);
                return new EpisodeDisplayEntry(path, rank);
            }));
    }

    private Dictionary<string, int> BuildEpisodeMarkerRankLookup(string seriesItemId)
    {
        if (string.IsNullOrWhiteSpace(seriesItemId))
        {
            return new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        }

        return appState.Playback.RecentSeriesPlays
            .Where(x => string.Equals(x.SeriesItemId, seriesItemId, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(x => x.PlayedUtc)
            .Take(3)
            .Select((x, index) => new { x.EpisodePath, Rank = index + 1 })
            .ToDictionary(x => x.EpisodePath, x => x.Rank, StringComparer.OrdinalIgnoreCase);
    }

    public sealed class EpisodeDisplayEntry
    {
        public EpisodeDisplayEntry(string filePath, int? markerRank)
        {
            FilePath = filePath;
            MarkerRank = markerRank;
            MarkerVisibility = markerRank.HasValue ? Visibility.Visible : Visibility.Collapsed;
            MarkerOpacity = markerRank switch
            {
                1 => 1.0,
                2 => 0.65,
                3 => 0.35,
                _ => 1.0
            };
        }

        public string FilePath { get; }
        public int? MarkerRank { get; }
        public Visibility MarkerVisibility { get; }
        public double MarkerOpacity { get; }
    }
}
