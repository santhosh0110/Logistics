using CommunityToolkit.Mvvm.ComponentModel;

namespace ShipFlow.Mobile.Core.Services;

public sealed partial class MobileLocalizationService : ObservableObject
{
    private static readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Strings =
        new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.OrdinalIgnoreCase)
        {
            ["en"] = new Dictionary<string, string>
            {
                ["FieldDashboard"] = "Field Dashboard",
                ["Pickups"] = "Assigned Pickups",
                ["Deliveries"] = "Assigned Deliveries",
                ["Scanner"] = "Barcode Scanner",
                ["OfflineBanner"] = "Offline Mode — Actions queued in SQLite until server sync",
                ["SyncNow"] = "Sync Now / Refresh",
                ["ProfileSettings"] = "Profile & Settings"
            },
            ["es"] = new Dictionary<string, string>
            {
                ["FieldDashboard"] = "Panel de Campo",
                ["Pickups"] = "Recolecciones Asignadas",
                ["Deliveries"] = "Entregas Asignadas",
                ["Scanner"] = "Escáner",
                ["OfflineBanner"] = "Modo Sin Conexión — En cola SQLite hasta sincronizar",
                ["SyncNow"] = "Sincronizar Ahora",
                ["ProfileSettings"] = "Perfil y Configuración"
            },
            ["fr"] = new Dictionary<string, string>
            {
                ["FieldDashboard"] = "Tableau Terrain",
                ["Pickups"] = "Enlèvements Assignés",
                ["Deliveries"] = "Livraisons Assignées",
                ["Scanner"] = "Scanner Code-barres",
                ["OfflineBanner"] = "Hors Ligne — Actions en file SQLite jusqu'à synchro",
                ["SyncNow"] = "Synchroniser",
                ["ProfileSettings"] = "Profil et Paramètres"
            },
            ["de"] = new Dictionary<string, string>
            {
                ["FieldDashboard"] = "Außendienst-Übersicht",
                ["Pickups"] = "Zugewiesene Abholungen",
                ["Deliveries"] = "Zugewiesene Zustellungen",
                ["Scanner"] = "Barcode-Scanner",
                ["OfflineBanner"] = "Offline-Modus — In SQLite-Warteschlange gespeichert",
                ["SyncNow"] = "Jetzt Synchronisieren",
                ["ProfileSettings"] = "Profil & Einstellungen"
            },
            ["ar"] = new Dictionary<string, string>
            {
                ["FieldDashboard"] = "لوحة الميدان",
                ["Pickups"] = "الاستلامات المخصصة",
                ["Deliveries"] = "التسليمات المخصصة",
                ["Scanner"] = "ماسح الباركود",
                ["OfflineBanner"] = "وضع عدم الاتصال — محفوظ في SQLite حتى المزامنة",
                ["SyncNow"] = "مزامنة الآن",
                ["ProfileSettings"] = "الملف والإعدادات"
            },
            ["hi"] = new Dictionary<string, string>
            {
                ["FieldDashboard"] = "फील्ड डैशबोर्ड",
                ["Pickups"] = "सौंपे गए पिकअप",
                ["Deliveries"] = "सौंपी गई डिलीवरी",
                ["Scanner"] = "बारकोड स्कैनर",
                ["OfflineBanner"] = "ऑफ़लाइन मोड — सिंक होने तक SQLite में सहेजा गया",
                ["SyncNow"] = "अभी सिंक करें",
                ["ProfileSettings"] = "प्रोफ़ाइल और सेटिंग्स"
            }
        };

    [ObservableProperty]
    private string _language = "en";

    [ObservableProperty]
    private string _unitSystem = "METRIC";

    [ObservableProperty]
    private string _timeZoneId = "UTC";

    [ObservableProperty]
    private bool _isDarkTheme;

    public bool IsRtl => string.Equals(Language, "ar", StringComparison.OrdinalIgnoreCase);

    public IReadOnlyList<string> SupportedLanguages { get; } = ["en", "es", "fr", "de", "ar", "hi"];
    public IReadOnlyList<string> SupportedUnitSystems { get; } = ["METRIC", "IMPERIAL"];
    public IReadOnlyList<string> SupportedTimeZones { get; } =
    [
        "UTC",
        "America/New_York",
        "Europe/London",
        "Europe/Berlin",
        "Asia/Dubai",
        "Asia/Kolkata",
        "Asia/Singapore"
    ];

    public string Translate(string key)
    {
        if (Strings.TryGetValue(Language, out var dict) && dict.TryGetValue(key, out var val))
        {
            return val;
        }

        return Strings["en"].TryGetValue(key, out var fallback) ? fallback : key;
    }

    public string FormatWeight(decimal weightKg)
        => string.Equals(UnitSystem, "IMPERIAL", StringComparison.OrdinalIgnoreCase)
            ? $"{weightKg * 2.20462m:F2} lb"
            : $"{weightKg:F3} kg";

    public string FormatTimestamp(DateTime utcTime)
    {
        try
        {
            var tz = TimeZoneInfo.FindSystemTimeZoneById(TimeZoneId);
            var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utcTime, DateTimeKind.Utc), tz);
            return local.ToString("yyyy-MM-dd HH:mm");
        }
        catch
        {
            return utcTime.ToString("yyyy-MM-dd HH:mm 'UTC'");
        }
    }

    partial void OnLanguageChanged(string value) => OnPropertyChanged(nameof(IsRtl));
}
