using ShipFlow.Mobile.Core.Models;
using ShipFlow.Mobile.Core.ViewModels;

namespace ShipFlow.Mobile.Views;

public sealed class AssignedPickupsPage : ShipFlowPageBase
{
    private readonly PickupsViewModel _vm;

    public AssignedPickupsPage(PickupsViewModel vm) : base(vm)
    {
        _vm = vm;

        var list = new CollectionView
        {
            SelectionMode = SelectionMode.Single,
            ItemTemplate = new DataTemplate(() =>
            {
                var awb = new Label { FontAttributes = FontAttributes.Bold, FontSize = 16, TextColor = BrandNavy };
                awb.SetBinding(Label.TextProperty, nameof(PickupDto.AwbNumber));

                var status = new Label { FontSize = 13, TextColor = BrandAccent };
                status.SetBinding(Label.TextProperty, nameof(PickupDto.Status));

                return Card(new VerticalStackLayout { Spacing = 4, Children = { awb, status } });
            })
        };
        list.SetBinding(ItemsView.ItemsSourceProperty, nameof(PickupsViewModel.Pickups));
        list.SelectionChanged += async (_, e) =>
        {
            if (e.CurrentSelection.FirstOrDefault() is PickupDto selected)
            {
                list.SelectedItem = null;
                await _vm.OpenPickupCommand.ExecuteAsync(selected);
            }
        };

        SetBody(new VerticalStackLayout
        {
            Spacing = 10,
            Children =
            {
                Heading("Assigned Pickups"),
                OutlineButton("Refresh List", nameof(PickupsViewModel.LoadCommand)),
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

public sealed class PickupDetailsPage : ShipFlowPageBase, IQueryAttributable
{
    private readonly PickupDetailsViewModel _vm;

    public PickupDetailsPage(PickupDetailsViewModel vm) : base(vm)
    {
        _vm = vm;

        var reasonPicker = new Picker { Title = "Failure Reason" };
        reasonPicker.SetBinding(Picker.ItemsSourceProperty, nameof(PickupDetailsViewModel.FailureReasons));
        reasonPicker.SetBinding(Picker.SelectedItemProperty, nameof(PickupDetailsViewModel.FailureReasonCode), BindingMode.TwoWay);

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
                        Heading("Confirm Parcel Pickup"),
                        InputField("Scanned / Confirmed AWB", nameof(PickupDetailsViewModel.AwbInput)),
                        InputField("Remarks (optional)", nameof(PickupDetailsViewModel.Remarks)),
                        PrimaryButton("Confirm Pickup", nameof(PickupDetailsViewModel.ConfirmPickupCommand)),
                        OutlineButton("Open Barcode Scanner", nameof(PickupDetailsViewModel.OpenScannerCommand))
                    }
                }),
                Card(new VerticalStackLayout
                {
                    Spacing = 10,
                    Children =
                    {
                        Heading("Report Failed Pickup"),
                        reasonPicker,
                        OutlineButton("Mark Pickup Failed", nameof(PickupDetailsViewModel.FailPickupCommand))
                    }
                })
            }
        });
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("Pickup", out var val) && val is PickupDto pickup)
        {
            _vm.Initialize(pickup);
        }
    }
}

public sealed class BarcodeScannerPage : ShipFlowPageBase, IQueryAttributable
{
    private readonly BarcodeScannerViewModel _vm;

    public BarcodeScannerPage(BarcodeScannerViewModel vm) : base(vm)
    {
        _vm = vm;

        SetBody(Card(new VerticalStackLayout
        {
            Spacing = 12,
            Children =
            {
                Heading("Barcode / QR Scanner"),
                Muted("Camera scan permission is checked automatically; hardware scanner wedges or manual AWB input also work seamlessly."),
                OutlineButton("Check Camera Permission", nameof(BarcodeScannerViewModel.CheckPermissionCommand)),
                InputField("AWB / Bag / Manifest Code", nameof(BarcodeScannerViewModel.ScannedCode)),
                PrimaryButton("Use Code", nameof(BarcodeScannerViewModel.SubmitScanCommand))
            }
        }));
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("TargetRoute", out var route) && route is string target)
        {
            _vm.TargetRoute = target;
        }
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _vm.CheckPermissionCommand.ExecuteAsync(null);
    }
}

public sealed class ReceivingPage : ShipFlowPageBase, IQueryAttributable
{
    private readonly WarehouseOperationsViewModel _vm;

    public ReceivingPage(WarehouseOperationsViewModel vm) : base(vm)
    {
        _vm = vm;

        var modeSwitch = new Switch();
        modeSwitch.SetBinding(Switch.IsToggledProperty, nameof(WarehouseOperationsViewModel.IsDestinationMode), BindingMode.TwoWay);

        var damagedSwitch = new Switch();
        damagedSwitch.SetBinding(Switch.IsToggledProperty, nameof(WarehouseOperationsViewModel.MarkAsDamaged), BindingMode.TwoWay);

        var condPicker = new Picker { Title = "Condition" };
        condPicker.SetBinding(Picker.ItemsSourceProperty, nameof(WarehouseOperationsViewModel.Conditions));
        condPicker.SetBinding(Picker.SelectedItemProperty, nameof(WarehouseOperationsViewModel.Condition), BindingMode.TwoWay);

        var customsPicker = new Picker { Title = "Customs Checkpoint Action" };
        customsPicker.SetBinding(Picker.ItemsSourceProperty, nameof(WarehouseOperationsViewModel.CustomsActions));
        customsPicker.SetBinding(Picker.SelectedItemProperty, nameof(WarehouseOperationsViewModel.CustomsAction), BindingMode.TwoWay);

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
                        Heading("Warehouse Inbound Receiving"),
                        new HorizontalStackLayout { Spacing = 8, Children = { Muted("Destination Mode (Off = Origin)"), modeSwitch } },
                        InputField("AWB Number", nameof(WarehouseOperationsViewModel.AwbNumber)),
                        condPicker,
                        new HorizontalStackLayout { Spacing = 8, Children = { Muted("Flag Damaged"), damagedSwitch } },
                        InputField("Discrepancy / Customs Notes", nameof(WarehouseOperationsViewModel.Notes)),
                        PrimaryButton("Record Receive Scan", nameof(WarehouseOperationsViewModel.ReceiveCommand))
                    }
                }),
                Card(new VerticalStackLayout
                {
                    Spacing = 10,
                    Children =
                    {
                        Heading("Cross-Border Customs Checkpoint"),
                        customsPicker,
                        AccentButton("Record Customs Scan (Offline Sync Ready)", nameof(WarehouseOperationsViewModel.RecordCustomsScanCommand))
                    }
                })
            }
        });
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("ScannedAwb", out var awb) && awb is string code)
        {
            _vm.AwbNumber = code;
        }
    }
}

public sealed class SortingPage : ShipFlowPageBase
{
    public SortingPage(WarehouseOperationsViewModel vm) : base(vm)
    {
        var sortPicker = new Picker { Title = "Sorting Category" };
        sortPicker.SetBinding(Picker.ItemsSourceProperty, nameof(WarehouseOperationsViewModel.SortCategories));
        sortPicker.SetBinding(Picker.SelectedItemProperty, nameof(WarehouseOperationsViewModel.SortingCategory), BindingMode.TwoWay);

        SetBody(Card(new VerticalStackLayout
        {
            Spacing = 10,
            Children =
            {
                Heading("Hub Parcel Sorting"),
                InputField("AWB Number", nameof(WarehouseOperationsViewModel.AwbNumber)),
                sortPicker,
                InputField("Sorting Remarks", nameof(WarehouseOperationsViewModel.Notes)),
                PrimaryButton("Submit Sort Scan", nameof(WarehouseOperationsViewModel.SortCommand))
            }
        }));
    }
}

public sealed class BaggingPage : ShipFlowPageBase
{
    private readonly BaggingViewModel _vm;

    public BaggingPage(BaggingViewModel vm) : base(vm)
    {
        _vm = vm;

        var destPicker = new Picker { Title = "Destination Branch", ItemDisplayBinding = new Binding("Name") };
        destPicker.SetBinding(Picker.ItemsSourceProperty, nameof(BaggingViewModel.Branches));
        destPicker.SetBinding(Picker.SelectedItemProperty, nameof(BaggingViewModel.DestinationBranch), BindingMode.TwoWay);

        var bagPicker = new Picker { Title = "Active Bag", ItemDisplayBinding = new Binding("BagCode") };
        bagPicker.SetBinding(Picker.ItemsSourceProperty, nameof(BaggingViewModel.Bags));
        bagPicker.SetBinding(Picker.SelectedItemProperty, nameof(BaggingViewModel.SelectedBag), BindingMode.TwoWay);

        var shipmentsList = new CollectionView
        {
            HeightRequest = 180,
            ItemTemplate = new DataTemplate(() =>
            {
                var awb = new Label { FontAttributes = FontAttributes.Bold, TextColor = BrandNavy };
                awb.SetBinding(Label.TextProperty, nameof(BagShipmentItemDto.AwbNumber));
                var removeBtn = new Button
                {
                    Text = "Unbag",
                    BackgroundColor = DangerBg,
                    TextColor = DangerText,
                    FontSize = 12,
                    Padding = new Thickness(10, 4)
                };
                removeBtn.Clicked += async (s, _) =>
                {
                    if ((s as BindableObject)?.BindingContext is BagShipmentItemDto item)
                    {
                        await _vm.UnbagShipmentCommand.ExecuteAsync(item);
                    }
                };
                return new HorizontalStackLayout { Spacing = 10, Children = { awb, removeBtn } };
            })
        };
        shipmentsList.SetBinding(ItemsView.ItemsSourceProperty, "SelectedBag.Shipments");

        SetBody(new VerticalStackLayout
        {
            Spacing = 12,
            Children =
            {
                Card(new VerticalStackLayout
                {
                    Spacing = 8,
                    Children =
                    {
                        Heading("Create Route Bag"),
                        destPicker,
                        InputField("Optional Bag Code", nameof(BaggingViewModel.NewBagCode)),
                        OutlineButton("Create Bag", nameof(BaggingViewModel.CreateBagCommand))
                    }
                }),
                Card(new VerticalStackLayout
                {
                    Spacing = 8,
                    Children =
                    {
                        Heading("Scan, Unbag & Seal"),
                        bagPicker,
                        InputField("Scan AWB to Bag", nameof(BaggingViewModel.AwbToBag)),
                        PrimaryButton("Add AWB to Bag", nameof(BaggingViewModel.AddAwbToBagCommand)),
                        AccentButton("Seal Selected Bag", nameof(BaggingViewModel.SealSelectedBagCommand)),
                        shipmentsList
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
