using ShipFlow.Mobile.Core.LocalDb;
using ShipFlow.Mobile.Core.Models;
using ShipFlow.Mobile.Core.ViewModels;
using ShipFlow.Mobile.Services;

namespace ShipFlow.Mobile.Views;

public sealed class OtpVerificationPage : ShipFlowPageBase, IQueryAttributable
{
    private readonly PodViewModel _vm;

    public OtpVerificationPage(PodViewModel vm) : base(vm)
    {
        _vm = vm;
        SetBody(Card(new VerticalStackLayout
        {
            Spacing = 10,
            Children =
            {
                Heading("Step 1: Receiver & OTP Verification"),
                Muted("Enter receiver full name and delivery OTP (when enabled by company policy)."),
                InputField("Receiver Name", nameof(PodViewModel.ReceiverName)),
                InputField("Delivery OTP", nameof(PodViewModel.OtpCode), keyboard: Keyboard.Numeric),
                PrimaryButton("Next: Signature Capture", nameof(PodViewModel.ProceedToSignatureCommand))
            }
        }));
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("Delivery", out var val) && val is DeliveryAssignmentDto delivery)
        {
            _vm.Initialize(delivery);
        }
    }
}

public sealed class SignatureCapturePage : ShipFlowPageBase
{
    private readonly PodViewModel _vm;
    private readonly SignatureCanvasDrawable _drawable = new();

    public SignatureCapturePage(PodViewModel vm) : base(vm)
    {
        _vm = vm;

        var graphicsView = new GraphicsView
        {
            Drawable = _drawable,
            HeightRequest = 220,
            BackgroundColor = Colors.White
        };

        graphicsView.StartInteraction += (_, e) =>
        {
            if (e.Touches.FirstOrDefault() is PointF pt)
            {
                _drawable.StartStroke(pt);
                graphicsView.Invalidate();
            }
        };
        graphicsView.DragInteraction += (_, e) =>
        {
            if (e.Touches.FirstOrDefault() is PointF pt)
            {
                _drawable.AddPoint(pt);
                graphicsView.Invalidate();
            }
        };

        var clearBtn = new Button { Text = "Clear Pad", BackgroundColor = SurfaceBg, TextColor = BrandNavy, BorderColor = BorderColor, BorderWidth = 1 };
        clearBtn.Clicked += (_, _) =>
        {
            _drawable.Clear();
            graphicsView.Invalidate();
        };

        var saveBtn = new Button { Text = "Save Signature & Continue", BackgroundColor = BrandNavy, TextColor = Colors.White, FontAttributes = FontAttributes.Bold };
        saveBtn.Clicked += async (_, _) =>
        {
            if (_drawable.HasStrokes)
            {
                _vm.SignaturePath = _drawable.SaveSvgFile(_vm.Delivery?.AwbNumber ?? "pod");
            }

            await _vm.SaveSignatureAndContinueCommand.ExecuteAsync(null);
        };

        SetBody(Card(new VerticalStackLayout
        {
            Spacing = 10,
            Children =
            {
                Heading("Step 2: Touch Signature Pad"),
                Muted("Draw recipient signature below."),
                new Border { Stroke = BorderColor, StrokeThickness = 1, Content = graphicsView },
                clearBtn,
                saveBtn
            }
        }));
    }
}

public sealed class PhotoCapturePage : ShipFlowPageBase
{
    public PhotoCapturePage(PodViewModel vm) : base(vm)
    {
        var methodPicker = new Picker { Title = "COD Payment Method" };
        methodPicker.SetBinding(Picker.ItemsSourceProperty, nameof(PodViewModel.CodMethods));
        methodPicker.SetBinding(Picker.SelectedItemProperty, nameof(PodViewModel.CodMethod), BindingMode.TwoWay);

        var photoLbl = new Label { FontSize = 12, TextColor = TextMuted };
        photoLbl.SetBinding(Label.TextProperty, nameof(PodViewModel.PhotoPath), stringFormat: "Captured: {0}");

        SetBody(Card(new VerticalStackLayout
        {
            Spacing = 10,
            Children =
            {
                Heading("Step 3: Photo Proof, COD & Final Submit"),
                OutlineButton("Capture POD Photo", nameof(PodViewModel.CapturePhotoCommand)),
                photoLbl,
                InputField("COD Amount Collected", nameof(PodViewModel.CodAmountText), keyboard: Keyboard.Numeric),
                methodPicker,
                PrimaryButton("Submit Delivery POD", nameof(PodViewModel.CompletePodCommand))
            }
        }));
    }
}

public sealed class FailedDeliveryPage : ShipFlowPageBase, IQueryAttributable
{
    private readonly FailedDeliveryViewModel _vm;

    public FailedDeliveryPage(FailedDeliveryViewModel vm) : base(vm)
    {
        _vm = vm;

        var reasonPicker = new Picker { Title = "Failure Reason Code" };
        reasonPicker.SetBinding(Picker.ItemsSourceProperty, nameof(FailedDeliveryViewModel.FailureReasons));
        reasonPicker.SetBinding(Picker.SelectedItemProperty, nameof(FailedDeliveryViewModel.FailureReasonCode), BindingMode.TwoWay);

        SetBody(Card(new VerticalStackLayout
        {
            Spacing = 10,
            Children =
            {
                Heading("Report Failed Delivery"),
                reasonPicker,
                InputField("Remarks / Courier Note", nameof(FailedDeliveryViewModel.Remarks)),
                OutlineButton("Capture Doorstep Photo", nameof(FailedDeliveryViewModel.CaptureEvidencePhotoCommand)),
                PrimaryButton("Submit Failed Attempt", nameof(FailedDeliveryViewModel.SubmitFailureCommand))
            }
        }));
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("Delivery", out var val) && val is DeliveryAssignmentDto delivery)
        {
            _vm.Initialize(delivery);
        }
    }
}

public sealed class OfflineQueuePage : ShipFlowPageBase
{
    private readonly OfflineQueueViewModel _vm;

    public OfflineQueuePage(OfflineQueueViewModel vm) : base(vm)
    {
        _vm = vm;

        var list = new CollectionView
        {
            ItemTemplate = new DataTemplate(() =>
            {
                var opLbl = new Label { FontAttributes = FontAttributes.Bold, TextColor = BrandNavy };
                opLbl.SetBinding(Label.TextProperty, nameof(OfflineSyncRecord.OperationType));

                var awbLbl = new Label { FontSize = 13, TextColor = TextPrimary };
                awbLbl.SetBinding(Label.TextProperty, nameof(OfflineSyncRecord.AwbNumber));

                var statusLbl = new Label { FontSize = 12, TextColor = OfflineText };
                statusLbl.SetBinding(Label.TextProperty, nameof(OfflineSyncRecord.SyncStatus));

                var errLbl = new Label { FontSize = 12, TextColor = DangerText };
                errLbl.SetBinding(Label.TextProperty, nameof(OfflineSyncRecord.ErrorMessage));

                var retryBtn = new Button { Text = "Retry", BackgroundColor = BrandAccent, TextColor = Colors.White, FontSize = 12 };
                retryBtn.Clicked += async (s, _) =>
                {
                    if ((s as BindableObject)?.BindingContext is OfflineSyncRecord row)
                    {
                        await _vm.RetryItemCommand.ExecuteAsync(row);
                    }
                };

                var dismissBtn = new Button { Text = "Clear", BackgroundColor = DangerBg, TextColor = DangerText, FontSize = 12 };
                dismissBtn.Clicked += async (s, _) =>
                {
                    if ((s as BindableObject)?.BindingContext is OfflineSyncRecord row)
                    {
                        await _vm.DismissItemCommand.ExecuteAsync(row);
                    }
                };

                return Card(new VerticalStackLayout
                {
                    Spacing = 4,
                    Children =
                    {
                        opLbl, awbLbl, statusLbl, errLbl,
                        new HorizontalStackLayout { Spacing = 8, Children = { retryBtn, dismissBtn } }
                    }
                });
            })
        };
        list.SetBinding(ItemsView.ItemsSourceProperty, nameof(OfflineQueueViewModel.QueueItems));

        SetBody(new VerticalStackLayout
        {
            Spacing = 10,
            Children =
            {
                Heading("Offline Sync Queue (SQLite)"),
                PrimaryButton("Sync Now", nameof(OfflineQueueViewModel.SyncNowCommand)),
                OutlineButton("Clear Synced Rows", nameof(OfflineQueueViewModel.ClearCompletedCommand)),
                list
            }
        });
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _vm.LoadCommand.ExecuteAsync(null);
    }
}

public sealed class SyncHistoryPage : ShipFlowPageBase
{
    private readonly SyncHistoryViewModel _vm;

    public SyncHistoryPage(SyncHistoryViewModel vm) : base(vm)
    {
        _vm = vm;

        var list = new CollectionView
        {
            ItemTemplate = new DataTemplate(() =>
            {
                var opLbl = new Label { FontAttributes = FontAttributes.Bold, TextColor = BrandNavy };
                opLbl.SetBinding(Label.TextProperty, nameof(SyncHistoryRecord.OperationType));

                var awbLbl = new Label { FontSize = 13, TextColor = TextPrimary };
                awbLbl.SetBinding(Label.TextProperty, nameof(SyncHistoryRecord.AwbNumber));

                var statusLbl = new Label { FontSize = 12, TextColor = SuccessText };
                statusLbl.SetBinding(Label.TextProperty, nameof(SyncHistoryRecord.SyncStatus));

                var msgLbl = new Label { FontSize = 12, TextColor = TextMuted };
                msgLbl.SetBinding(Label.TextProperty, nameof(SyncHistoryRecord.Message));

                return Card(new VerticalStackLayout { Spacing = 4, Children = { opLbl, awbLbl, statusLbl, msgLbl } });
            })
        };
        list.SetBinding(ItemsView.ItemsSourceProperty, nameof(SyncHistoryViewModel.HistoryItems));

        SetBody(new VerticalStackLayout
        {
            Spacing = 10,
            Children =
            {
                Heading("Synchronized History Logs"),
                OutlineButton("Refresh History", nameof(SyncHistoryViewModel.LoadCommand)),
                list
            }
        });
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _vm.LoadCommand.ExecuteAsync(null);
    }
}
