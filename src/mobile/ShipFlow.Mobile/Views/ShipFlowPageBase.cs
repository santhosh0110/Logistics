using System.ComponentModel;
using Microsoft.Maui.Controls.Shapes;
using ShipFlow.Mobile.Core.Services;
using ShipFlow.Mobile.Core.ViewModels;

namespace ShipFlow.Mobile.Views;

public abstract class ShipFlowPageBase : ContentPage
{
    protected static readonly Color BrandNavy = Color.FromArgb("#1E3A8A");
    protected static readonly Color BrandAccent = Color.FromArgb("#0284C7");
    protected static readonly Color CanvasBg = Color.FromArgb("#F8FAFC");
    protected static readonly Color DarkCanvasBg = Color.FromArgb("#0F172A");
    protected static readonly Color SurfaceBg = Colors.White;
    protected static readonly Color DarkSurfaceBg = Color.FromArgb("#1E293B");
    protected static readonly Color BorderColor = Color.FromArgb("#CBD5E1");
    protected static readonly Color DarkBorderColor = Color.FromArgb("#334155");
    protected static readonly Color TextPrimary = Color.FromArgb("#0F172A");
    protected static readonly Color TextMuted = Color.FromArgb("#475569");
    protected static readonly Color DarkMuted = Color.FromArgb("#94A3B8");
    protected static readonly Color DangerBg = Color.FromArgb("#FFE4E6");
    protected static readonly Color DangerText = Color.FromArgb("#BE123C");
    protected static readonly Color SuccessBg = Color.FromArgb("#D1FAE5");
    protected static readonly Color SuccessText = Color.FromArgb("#047857");
    protected static readonly Color OfflineBg = Color.FromArgb("#FEF3C7");
    protected static readonly Color OfflineText = Color.FromArgb("#B45309");

    private MobileLocalizationService? _localization;

    protected ShipFlowPageBase(BaseViewModel viewModel)
    {
        BindingContext = viewModel;
        this.SetAppThemeColor(BackgroundColorProperty, CanvasBg, DarkCanvasBg);
        SetBinding(TitleProperty, new Binding(nameof(BaseViewModel.Title)));
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        AttachLocalization();
        ApplyGlobalPresentation();
    }

    protected override void OnDisappearing()
    {
        if (_localization is not null)
        {
            _localization.PropertyChanged -= OnLocalizationChanged;
            _localization = null;
        }
        base.OnDisappearing();
    }

    private void AttachLocalization()
    {
        var resolved = Handler?.MauiContext?.Services.GetService<MobileLocalizationService>();
        if (resolved is null || ReferenceEquals(_localization, resolved)) return;

        if (_localization is not null)
        {
            _localization.PropertyChanged -= OnLocalizationChanged;
        }

        _localization = resolved;
        _localization.PropertyChanged += OnLocalizationChanged;
    }

    private void OnLocalizationChanged(object? sender, PropertyChangedEventArgs e)
        => MainThread.BeginInvokeOnMainThread(ApplyGlobalPresentation);

    private void ApplyGlobalPresentation()
    {
        if (_localization is null) return;
        FlowDirection = _localization.IsRtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        if (Application.Current is not null)
        {
            Application.Current.UserAppTheme = _localization.IsDarkTheme ? AppTheme.Dark : AppTheme.Light;
        }
    }

    protected void SetBody(View body)
    {
        var offlineBanner = new Border
        {
            BackgroundColor = OfflineBg,
            Stroke = Colors.Transparent,
            StrokeShape = new RoundRectangle { CornerRadius = 8 },
            Padding = new Thickness(12, 8),
            Content = new Label
            {
                TextColor = OfflineText,
                FontSize = 13,
                FontAttributes = FontAttributes.Bold,
                Text = "Offline Mode — Actions queued in SQLite until server sync"
            }
        };
        offlineBanner.SetBinding(IsVisibleProperty, nameof(BaseViewModel.IsOnline), converter: new InverseBoolConverter());

        var errorLabel = new Label
        {
            TextColor = DangerText,
            FontSize = 13,
            BackgroundColor = DangerBg,
            Padding = new Thickness(12, 8)
        };
        errorLabel.SetBinding(Label.TextProperty, nameof(BaseViewModel.ErrorMessage));
        errorLabel.SetBinding(IsVisibleProperty, nameof(BaseViewModel.ErrorMessage), converter: new StringNotEmptyConverter());

        var statusLabel = new Label
        {
            TextColor = SuccessText,
            FontSize = 13,
            BackgroundColor = SuccessBg,
            Padding = new Thickness(12, 8)
        };
        statusLabel.SetBinding(Label.TextProperty, nameof(BaseViewModel.StatusMessage));
        statusLabel.SetBinding(IsVisibleProperty, nameof(BaseViewModel.StatusMessage), converter: new StringNotEmptyConverter());

        var busyIndicator = new ActivityIndicator { Color = BrandNavy, HorizontalOptions = LayoutOptions.Center };
        busyIndicator.SetBinding(ActivityIndicator.IsRunningProperty, nameof(BaseViewModel.IsBusy));
        busyIndicator.SetBinding(IsVisibleProperty, nameof(BaseViewModel.IsBusy));

        var stack = new VerticalStackLayout
        {
            Spacing = 12,
            Padding = new Thickness(16),
            Children = { offlineBanner, errorLabel, statusLabel, busyIndicator, body }
        };

        Content = new ScrollView { Content = stack };
    }

    protected static Border Card(View content)
    {
        var border = new Border
        {
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = 10 },
            Padding = new Thickness(14),
            Content = content
        };
        border.SetAppThemeColor(Border.BackgroundColorProperty, SurfaceBg, DarkSurfaceBg);
        border.SetAppTheme(Border.StrokeProperty, new SolidColorBrush(BorderColor), new SolidColorBrush(DarkBorderColor));
        return border;
    }

    protected static Label Heading(string text)
    {
        var label = new Label
        {
            Text = text,
            FontSize = 18,
            FontAttributes = FontAttributes.Bold
        };
        label.SetAppThemeColor(Label.TextColorProperty, BrandNavy, Color.FromArgb("#93C5FD"));
        return label;
    }

    protected static Label Muted(string text)
    {
        var label = new Label
        {
            Text = text,
            FontSize = 13
        };
        label.SetAppThemeColor(Label.TextColorProperty, TextMuted, DarkMuted);
        return label;
    }

    protected static Entry InputField(string placeholder, string bindingPath, bool isPassword = false, Keyboard? keyboard = null)
    {
        var entry = new Entry
        {
            Placeholder = placeholder,
            IsPassword = isPassword,
            Keyboard = keyboard ?? Keyboard.Default
        };
        entry.SetAppThemeColor(Entry.TextColorProperty, TextPrimary, Colors.White);
        entry.SetAppThemeColor(Entry.BackgroundColorProperty, SurfaceBg, DarkSurfaceBg);
        entry.SetBinding(Entry.TextProperty, bindingPath, BindingMode.TwoWay);
        return entry;
    }

    protected static Button PrimaryButton(string text, string commandPath, object? commandParameter = null)
    {
        var btn = new Button
        {
            Text = text,
            BackgroundColor = BrandNavy,
            TextColor = Colors.White,
            CornerRadius = 8,
            FontAttributes = FontAttributes.Bold
        };
        btn.SetBinding(Button.CommandProperty, commandPath);
        if (commandParameter is not null) btn.CommandParameter = commandParameter;
        return btn;
    }

    protected static Button AccentButton(string text, string commandPath, object? commandParameter = null)
    {
        var btn = new Button
        {
            Text = text,
            BackgroundColor = BrandAccent,
            TextColor = Colors.White,
            CornerRadius = 8,
            FontAttributes = FontAttributes.Bold
        };
        btn.SetBinding(Button.CommandProperty, commandPath);
        if (commandParameter is not null) btn.CommandParameter = commandParameter;
        return btn;
    }

    protected static Button OutlineButton(string text, string commandPath, object? commandParameter = null)
    {
        var btn = new Button
        {
            Text = text,
            BorderWidth = 1,
            CornerRadius = 8
        };
        btn.SetAppThemeColor(Button.BackgroundColorProperty, SurfaceBg, DarkSurfaceBg);
        btn.SetAppThemeColor(Button.TextColorProperty, BrandNavy, Color.FromArgb("#E2E8F0"));
        btn.SetAppThemeColor(Button.BorderColorProperty, BorderColor, DarkBorderColor);
        btn.SetBinding(Button.CommandProperty, commandPath);
        if (commandParameter is not null) btn.CommandParameter = commandParameter;
        return btn;
    }
}

public sealed class InverseBoolConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture)
        => value is bool b && !b;

    public object ConvertBack(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture)
        => value is bool b && !b;
}

public sealed class StringNotEmptyConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture)
        => value is string s && !string.IsNullOrWhiteSpace(s);

    public object ConvertBack(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture)
        => throw new NotSupportedException();
}
