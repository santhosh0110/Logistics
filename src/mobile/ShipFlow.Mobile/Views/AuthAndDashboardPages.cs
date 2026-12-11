using ShipFlow.Mobile.Core.ViewModels;

namespace ShipFlow.Mobile.Views;

public sealed class SplashPage : ShipFlowPageBase
{
    private readonly SplashViewModel _vm;

    public SplashPage(SplashViewModel vm) : base(vm)
    {
        _vm = vm;
        Shell.SetNavBarIsVisible(this, false);
        Content = new VerticalStackLayout
        {
            VerticalOptions = LayoutOptions.Center,
            HorizontalOptions = LayoutOptions.Center,
            Spacing = 12,
            Children =
            {
                new Label { Text = "ShipFlow", FontSize = 34, FontAttributes = FontAttributes.Bold, TextColor = BrandNavy, HorizontalOptions = LayoutOptions.Center },
                new Label { Text = "Field Operations & Courier Companion", FontSize = 14, TextColor = TextMuted, HorizontalOptions = LayoutOptions.Center },
                new ActivityIndicator { IsRunning = true, Color = BrandAccent }
            }
        };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _vm.InitializeCommand.ExecuteAsync(null);
    }
}

public sealed class LoginPage : ShipFlowPageBase
{
    private readonly LoginViewModel _vm;

    public LoginPage(LoginViewModel vm) : base(vm)
    {
        _vm = vm;
        Shell.SetNavBarIsVisible(this, false);
        SetBody(Card(new VerticalStackLayout
        {
            Spacing = 12,
            Children =
            {
                Heading("ShipFlow Field Login"),
                Muted("Sign in with your Mobile/Operations courier or warehouse account."),
                InputField("Email", nameof(LoginViewModel.Email), keyboard: Keyboard.Email),
                InputField("Password", nameof(LoginViewModel.Password), isPassword: true),
                InputField("API Base URL", nameof(LoginViewModel.ApiBaseUrl), keyboard: Keyboard.Url),
                PrimaryButton("Sign In", nameof(LoginViewModel.SignInCommand))
            }
        }));
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _vm.LoadDefaultsCommand.ExecuteAsync(null);
    }
}

public sealed class DashboardPage : ShipFlowPageBase
{
    private readonly DashboardViewModel _vm;

    public DashboardPage(DashboardViewModel vm) : base(vm)
    {
        _vm = vm;

        var userLabel = new Label { FontSize = 20, FontAttributes = FontAttributes.Bold, TextColor = BrandNavy };
        userLabel.SetBinding(Label.TextProperty, nameof(DashboardViewModel.UserName));

        var branchLabel = new Label { FontSize = 13, TextColor = TextMuted };
        branchLabel.SetBinding(Label.TextProperty, nameof(DashboardViewModel.BranchSummary));

        var pickupLbl = new Label { FontSize = 24, FontAttributes = FontAttributes.Bold, TextColor = BrandNavy };
        pickupLbl.SetBinding(Label.TextProperty, nameof(DashboardViewModel.PickupCount));

        var delLbl = new Label { FontSize = 24, FontAttributes = FontAttributes.Bold, TextColor = BrandAccent };
        delLbl.SetBinding(Label.TextProperty, nameof(DashboardViewModel.DeliveryCount));

        var tripLbl = new Label { FontSize = 24, FontAttributes = FontAttributes.Bold, TextColor = TextPrimary };
        tripLbl.SetBinding(Label.TextProperty, nameof(DashboardViewModel.TripCount));

        var queueLbl = new Label { FontSize = 24, FontAttributes = FontAttributes.Bold, TextColor = OfflineText };
        queueLbl.SetBinding(Label.TextProperty, nameof(BaseViewModel.PendingSyncCount));

        var kpiGrid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitionCollection(new ColumnDefinition(), new ColumnDefinition()),
            RowDefinitions = new RowDefinitionCollection(new RowDefinition(), new RowDefinition()),
            ColumnSpacing = 10,
            RowSpacing = 10
        };
        kpiGrid.Add(Card(new VerticalStackLayout { Children = { Muted("Pickups"), pickupLbl } }), 0, 0);
        kpiGrid.Add(Card(new VerticalStackLayout { Children = { Muted("Deliveries"), delLbl } }), 1, 0);
        kpiGrid.Add(Card(new VerticalStackLayout { Children = { Muted("Line-Haul Trips"), tripLbl } }), 0, 1);
        kpiGrid.Add(Card(new VerticalStackLayout { Children = { Muted("Pending Sync"), queueLbl } }), 1, 1);

        var actions = new VerticalStackLayout
        {
            Spacing = 8,
            Children =
            {
                Heading("Field & Hub Workflows"),
                PrimaryButton("Sync Now / Refresh", nameof(DashboardViewModel.RefreshCommand)),
                AccentButton("Barcode Scanner", nameof(DashboardViewModel.NavigateCommand), "scanner"),
                OutlineButton("Assigned Pickups", nameof(DashboardViewModel.NavigateCommand), "pickups"),
                OutlineButton("Assigned Deliveries", nameof(DashboardViewModel.NavigateCommand), "deliveries"),
                OutlineButton("Hub Receiving (Origin / Dest)", nameof(DashboardViewModel.NavigateCommand), "receiving"),
                OutlineButton("Sorting & Routing", nameof(DashboardViewModel.NavigateCommand), "sorting"),
                OutlineButton("Bagging & Sealing", nameof(DashboardViewModel.NavigateCommand), "bagging"),
                OutlineButton("Manifest Verification", nameof(DashboardViewModel.NavigateCommand), "manifest"),
                OutlineButton("Dispatch & Transit Events", nameof(DashboardViewModel.NavigateCommand), "dispatch"),
                OutlineButton("Offline Sync Queue", nameof(DashboardViewModel.NavigateCommand), "offline-queue"),
                OutlineButton("Sync History Logs", nameof(DashboardViewModel.NavigateCommand), "sync-history"),
                OutlineButton("Profile & Settings", nameof(DashboardViewModel.NavigateCommand), "profile")
            }
        };

        SetBody(new VerticalStackLayout
        {
            Spacing = 14,
            Children =
            {
                Card(new VerticalStackLayout { Spacing = 4, Children = { userLabel, branchLabel } }),
                kpiGrid,
                actions
            }
        });
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _vm.RefreshCommand.ExecuteAsync(null);
    }
}

public sealed class ProfileSettingsPage : ShipFlowPageBase
{
    private readonly ProfileSettingsViewModel _vm;

    public ProfileSettingsPage(ProfileSettingsViewModel vm) : base(vm)
    {
        _vm = vm;

        var nameLbl = new Label { FontSize = 18, FontAttributes = FontAttributes.Bold, TextColor = BrandNavy };
        nameLbl.SetBinding(Label.TextProperty, nameof(ProfileSettingsViewModel.FullName));
        var emailLbl = new Label { FontSize = 13, TextColor = TextMuted };
        emailLbl.SetBinding(Label.TextProperty, nameof(ProfileSettingsViewModel.Email));
        var rolesLbl = new Label { FontSize = 13, TextColor = TextPrimary };
        rolesLbl.SetBinding(Label.TextProperty, nameof(ProfileSettingsViewModel.RolesSummary), stringFormat: "Roles: {0}");
        var permsLbl = new Label { FontSize = 12, TextColor = TextMuted };
        permsLbl.SetBinding(Label.TextProperty, nameof(ProfileSettingsViewModel.PermissionsSummary), stringFormat: "Permissions: {0}");

        var branchPicker = new Picker { Title = "Active Branch", ItemDisplayBinding = new Binding("Name") };
        branchPicker.SetBinding(Picker.ItemsSourceProperty, nameof(ProfileSettingsViewModel.Branches));
        branchPicker.SetBinding(Picker.SelectedItemProperty, nameof(ProfileSettingsViewModel.SelectedBranch), BindingMode.TwoWay);

        var languagePicker = new Picker { Title = "Language (i18n / RTL)" };
        languagePicker.SetBinding(Picker.ItemsSourceProperty, nameof(ProfileSettingsViewModel.Languages));
        languagePicker.SetBinding(Picker.SelectedItemProperty, nameof(ProfileSettingsViewModel.SelectedLanguage), BindingMode.TwoWay);

        var unitPicker = new Picker { Title = "Weight Units (METRIC / IMPERIAL)" };
        unitPicker.SetBinding(Picker.ItemsSourceProperty, nameof(ProfileSettingsViewModel.UnitSystems));
        unitPicker.SetBinding(Picker.SelectedItemProperty, nameof(ProfileSettingsViewModel.SelectedUnitSystem), BindingMode.TwoWay);

        var tzPicker = new Picker { Title = "Display TimeZone (IANA)" };
        tzPicker.SetBinding(Picker.ItemsSourceProperty, nameof(ProfileSettingsViewModel.TimeZones));
        tzPicker.SetBinding(Picker.SelectedItemProperty, nameof(ProfileSettingsViewModel.SelectedTimeZoneId), BindingMode.TwoWay);

        var darkSwitch = new Switch();
        darkSwitch.SetBinding(Switch.IsToggledProperty, nameof(ProfileSettingsViewModel.IsDarkTheme), BindingMode.TwoWay);
        var darkRow = new HorizontalStackLayout
        {
            Spacing = 12,
            VerticalOptions = LayoutOptions.Center,
            Children = { Muted("Dark Mode"), darkSwitch }
        };

        SetBody(new VerticalStackLayout
        {
            Spacing = 12,
            Children =
            {
                Card(new VerticalStackLayout { Spacing = 6, Children = { nameLbl, emailLbl, rolesLbl, permsLbl } }),
                Card(new VerticalStackLayout
                {
                    Spacing = 10,
                    Children =
                    {
                        Heading("Global Preferences (v2.0)"),
                        languagePicker,
                        unitPicker,
                        tzPicker,
                        darkRow
                    }
                }),
                Card(new VerticalStackLayout
                {
                    Spacing = 10,
                    Children =
                    {
                        Heading("Active Branch & Server"),
                        branchPicker,
                        InputField("API Base URL", nameof(ProfileSettingsViewModel.ApiBaseUrl), keyboard: Keyboard.Url),
                        PrimaryButton("Save Settings & Preferences", nameof(ProfileSettingsViewModel.SaveSettingsCommand)),
                        OutlineButton("Sign Out", nameof(ProfileSettingsViewModel.LogoutCommand))
                    }
                })
            }
        });
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _vm.LoadCommand.ExecuteAsync(null);
    }
}
