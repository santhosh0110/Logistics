using ShipFlow.Mobile.Core.Models;
using ShipFlow.Mobile.Core.ViewModels;

namespace ShipFlow.Mobile.Views;

public sealed class ManifestPage : ShipFlowPageBase
{
    private readonly ManifestAndDispatchViewModel _vm;

    public ManifestPage(ManifestAndDispatchViewModel vm) : base(vm)
    {
        _vm = vm;

        var picker = new Picker { Title = "Select Manifest", ItemDisplayBinding = new Binding("ManifestNumber") };
        picker.SetBinding(Picker.ItemsSourceProperty, nameof(ManifestAndDispatchViewModel.Manifests));
        picker.SetBinding(Picker.SelectedItemProperty, nameof(ManifestAndDispatchViewModel.SelectedManifest), BindingMode.TwoWay);

        SetBody(Card(new VerticalStackLayout
        {
            Spacing = 10,
            Children =
            {
                Heading("Manifest Verification & Closure"),
                OutlineButton("Reload Manifests", nameof(ManifestAndDispatchViewModel.LoadCommand)),
                picker,
                InputField("Scan Bag ID or AWB", nameof(ManifestAndDispatchViewModel.ScanBagOrAwb)),
                PrimaryButton("Attach to Manifest", nameof(ManifestAndDispatchViewModel.AddItemToManifestCommand)),
                AccentButton("Close Manifest", nameof(ManifestAndDispatchViewModel.CloseManifestCommand))
            }
        }));
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _vm.LoadCommand.ExecuteAsync(null);
    }
}

public sealed class DispatchPage : ShipFlowPageBase
{
    private readonly ManifestAndDispatchViewModel _vm;

    public DispatchPage(ManifestAndDispatchViewModel vm) : base(vm)
    {
        _vm = vm;

        var mfPicker = new Picker { Title = "Manifest / Trip", ItemDisplayBinding = new Binding("ManifestNumber") };
        mfPicker.SetBinding(Picker.ItemsSourceProperty, nameof(ManifestAndDispatchViewModel.Manifests));
        mfPicker.SetBinding(Picker.SelectedItemProperty, nameof(ManifestAndDispatchViewModel.SelectedManifest), BindingMode.TwoWay);

        var eventPicker = new Picker { Title = "Transit Event Type" };
        eventPicker.SetBinding(Picker.ItemsSourceProperty, nameof(ManifestAndDispatchViewModel.TransitEventTypes));
        eventPicker.SetBinding(Picker.SelectedItemProperty, nameof(ManifestAndDispatchViewModel.EventType), BindingMode.TwoWay);

        SetBody(new VerticalStackLayout
        {
            Spacing = 12,
            Children =
            {
                Card(new VerticalStackLayout
                {
                    Spacing = 10,
                    Children =
                    {
                        Heading("Confirm Departure"),
                        mfPicker,
                        PrimaryButton("Confirm Manifest Dispatch", nameof(ManifestAndDispatchViewModel.DispatchManifestCommand))
                    }
                }),
                Card(new VerticalStackLayout
                {
                    Spacing = 10,
                    Children =
                    {
                        Heading("Record Transit Checkpoint"),
                        eventPicker,
                        InputField("Location / Hub Name", nameof(ManifestAndDispatchViewModel.CheckpointLocation)),
                        InputField("Remarks", nameof(ManifestAndDispatchViewModel.Remarks)),
                        AccentButton("Log Checkpoint + GPS", nameof(ManifestAndDispatchViewModel.LogTransitCheckpointCommand))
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

public sealed class AssignedDeliveriesPage : ShipFlowPageBase
{
    private readonly DeliveriesViewModel _vm;

    public AssignedDeliveriesPage(DeliveriesViewModel vm) : base(vm)
    {
        _vm = vm;

        var list = new CollectionView
        {
            SelectionMode = SelectionMode.Single,
            ItemTemplate = new DataTemplate(() =>
            {
                var awb = new Label { FontAttributes = FontAttributes.Bold, FontSize = 16, TextColor = BrandNavy };
                awb.SetBinding(Label.TextProperty, nameof(DeliveryAssignmentDto.AwbNumber));

                var status = new Label { FontSize = 13, TextColor = BrandAccent };
                status.SetBinding(Label.TextProperty, nameof(DeliveryAssignmentDto.CurrentStatus));

                return Card(new VerticalStackLayout { Spacing = 4, Children = { awb, status } });
            })
        };
        list.SetBinding(ItemsView.ItemsSourceProperty, nameof(DeliveriesViewModel.Deliveries));
        list.SelectionChanged += async (_, e) =>
        {
            if (e.CurrentSelection.FirstOrDefault() is DeliveryAssignmentDto selected)
            {
                list.SelectedItem = null;
                await _vm.OpenDeliveryCommand.ExecuteAsync(selected);
            }
        };

        SetBody(new VerticalStackLayout
        {
            Spacing = 10,
            Children =
            {
                Heading("Assigned Last-Mile Deliveries"),
                OutlineButton("Refresh Run Sheet", nameof(DeliveriesViewModel.LoadCommand)),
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

public sealed class DeliveryDetailsPage : ShipFlowPageBase, IQueryAttributable
{
    private readonly DeliveryDetailsViewModel _vm;

    public DeliveryDetailsPage(DeliveryDetailsViewModel vm) : base(vm)
    {
        _vm = vm;

        var awbLabel = new Label { FontSize = 20, FontAttributes = FontAttributes.Bold, TextColor = BrandNavy };
        awbLabel.SetBinding(Label.TextProperty, "Delivery.AwbNumber");

        var statusLabel = new Label { FontSize = 13, TextColor = BrandAccent };
        statusLabel.SetBinding(Label.TextProperty, "Delivery.CurrentStatus");

        SetBody(Card(new VerticalStackLayout
        {
            Spacing = 10,
            Children =
            {
                awbLabel,
                statusLabel,
                InputField("Address / Map Query", nameof(DeliveryDetailsViewModel.DestinationQuery)),
                InputField("Receiver Phone", nameof(DeliveryDetailsViewModel.ReceiverPhone), keyboard: Keyboard.Telephone),
                OutlineButton("Open Maps Navigation", nameof(DeliveryDetailsViewModel.NavigateMapCommand)),
                OutlineButton("Call Receiver", nameof(DeliveryDetailsViewModel.CallReceiverCommand)),
                PrimaryButton("Capture POD & Deliver", nameof(DeliveryDetailsViewModel.StartPodCommand)),
                AccentButton("Report Failed Attempt", nameof(DeliveryDetailsViewModel.MarkFailedCommand))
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
