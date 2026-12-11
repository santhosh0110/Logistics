import { createContext, useContext, useEffect, useState, type ReactNode } from 'react';
import { apiRequest } from '../api/client';

export type SupportedLang = 'en' | 'es' | 'fr' | 'de' | 'ar' | 'hi';
export type UnitSystem = 'METRIC' | 'IMPERIAL';
export type ThemeMode = 'light' | 'dark';

export const LANG_OPTIONS: { code: SupportedLang; label: string }[] = [
  { code: 'en', label: 'English' },
  { code: 'es', label: 'Español' },
  { code: 'fr', label: 'Français' },
  { code: 'de', label: 'Deutsch' },
  { code: 'ar', label: 'العربية (RTL)' },
  { code: 'hi', label: 'हिन्दी' },
];

export const TIMEZONE_OPTIONS = [
  'UTC',
  'America/New_York',
  'Europe/London',
  'Europe/Berlin',
  'Asia/Dubai',
  'Asia/Kolkata',
  'Asia/Singapore',
];

const DICT: Record<SupportedLang, Record<string, string>> = {
  en: {
    trackTitle: 'Track Your Shipment',
    trackSubtitle: 'Enter your Air Waybill (AWB) number for real-time global milestone updates.',
    trackBtn: 'Track',
    trackAwb: 'Track AWB',
    dashboard: 'Dashboard',
    book: 'Book Shipment',
    rates: 'Rate Calculator',
    shipments: 'My Shipments',
    addresses: 'Address Book',
    invoices: 'Invoices',
    support: 'Support & Privacy',
    signIn: 'Sign In',
    register: 'Register',
    logout: 'Logout',
    dark: 'Dark',
    light: 'Light',
  },
  es: {
    trackTitle: 'Rastrea tu Envío',
    trackSubtitle: 'Ingresa tu número AWB para actualizaciones globales en tiempo real.',
    trackBtn: 'Rastrear',
    trackAwb: 'Rastrear AWB',
    dashboard: 'Panel',
    book: 'Reservar Envío',
    rates: 'Tarifas',
    shipments: 'Mis Envíos',
    addresses: 'Direcciones',
    invoices: 'Facturas',
    support: 'Soporte y Privacidad',
    signIn: 'Iniciar sesión',
    register: 'Registrarse',
    logout: 'Salir',
    dark: 'Oscuro',
    light: 'Claro',
  },
  fr: {
    trackTitle: 'Suivre votre Colis',
    trackSubtitle: 'Entrez votre numéro AWB pour le suivi international en temps réel.',
    trackBtn: 'Suivre',
    trackAwb: 'Suivi AWB',
    dashboard: 'Tableau de bord',
    book: 'Expédier',
    rates: 'Tarifs',
    shipments: 'Mes Envois',
    addresses: 'Adresses',
    invoices: 'Factures',
    support: 'Support & Confidentialité',
    signIn: 'Connexion',
    register: "S'inscrire",
    logout: 'Déconnexion',
    dark: 'Sombre',
    light: 'Clair',
  },
  de: {
    trackTitle: 'Sendung Verfolgen',
    trackSubtitle: 'Geben Sie Ihre AWB-Nummer für weltweite Echtzeit-Updates ein.',
    trackBtn: 'Suchen',
    trackAwb: 'AWB Tracking',
    dashboard: 'Übersicht',
    book: 'Sendung buchen',
    rates: 'Tarifrechner',
    shipments: 'Meine Sendungen',
    addresses: 'Adressbuch',
    invoices: 'Rechnungen',
    support: 'Support & DSGVO',
    signIn: 'Anmelden',
    register: 'Registrieren',
    logout: 'Abmelden',
    dark: 'Dunkel',
    light: 'Hell',
  },
  ar: {
    trackTitle: 'تتبع شحنتك',
    trackSubtitle: 'أدخل رقم بوليصة الشحن الجوي لمتابعة التحديثات العالمية لحظة بلحظة.',
    trackBtn: 'تتبع',
    trackAwb: 'تتبع الشحنة',
    dashboard: 'لوحة التحكم',
    book: 'حجز شحنة',
    rates: 'حاسبة الأسعار',
    shipments: 'شحناتي',
    addresses: 'دفتر العناوين',
    invoices: 'الفواتير',
    support: 'الدعم والخصوصية',
    signIn: 'تسجيل الدخول',
    register: 'حساب جديد',
    logout: 'خروج',
    dark: 'داكن',
    light: 'فاتح',
  },
  hi: {
    trackTitle: 'अपना शिपमेंट ट्रैक करें',
    trackSubtitle: 'रीयल-टाइम वैश्विक अपडेट के लिए अपना AWB नंबर दर्ज करें।',
    trackBtn: 'ट्रैक करें',
    trackAwb: 'AWB ट्रैक',
    dashboard: 'डैशबोर्ड',
    book: 'बुक शिपमेंट',
    rates: 'दर कैलकुलेटर',
    shipments: 'मेरे शिपमेंट',
    addresses: 'पता पुस्तिका',
    invoices: 'चालान',
    support: 'सहायता और गोपनीयता',
    signIn: 'साइन इन',
    register: 'रजिस्टर',
    logout: 'लॉग आउट',
    dark: 'डार्क',
    light: 'लाइट',
  },
};

interface GlobalContextValue {
  lang: SupportedLang;
  setLang: (lang: SupportedLang, syncServer?: boolean) => void;
  dir: 'ltr' | 'rtl';
  theme: ThemeMode;
  toggleTheme: () => void;
  unitSystem: UnitSystem;
  setUnitSystem: (u: UnitSystem, syncServer?: boolean) => void;
  timeZone: string;
  setTimeZone: (tz: string, syncServer?: boolean) => void;
  t: (key: string) => string;
  formatWeight: (weightKg: number) => string;
  formatDateTime: (isoUtc: string) => string;
}

const GlobalContext = createContext<GlobalContextValue | null>(null);

export function GlobalProvider({ children }: { children: ReactNode }) {
  const [lang, setLangState] = useState<SupportedLang>(() => (localStorage.getItem('sf_cust_lang') as SupportedLang) || 'en');
  const [theme, setTheme] = useState<ThemeMode>(() => (localStorage.getItem('sf_cust_theme') as ThemeMode) || 'light');
  const [unitSystem, setUnitState] = useState<UnitSystem>(() => (localStorage.getItem('sf_cust_unit') as UnitSystem) || 'METRIC');
  const [timeZone, setTzState] = useState<string>(() => localStorage.getItem('sf_cust_tz') || 'UTC');

  const dir: 'ltr' | 'rtl' = lang === 'ar' ? 'rtl' : 'ltr';

  useEffect(() => {
    localStorage.setItem('sf_cust_lang', lang);
    document.documentElement.lang = lang;
    document.documentElement.dir = dir;
  }, [lang, dir]);

  useEffect(() => {
    localStorage.setItem('sf_cust_theme', theme);
    document.documentElement.setAttribute('data-theme', theme);
  }, [theme]);

  useEffect(() => {
    localStorage.setItem('sf_cust_unit', unitSystem);
  }, [unitSystem]);

  useEffect(() => {
    localStorage.setItem('sf_cust_tz', timeZone);
  }, [timeZone]);

  const persistServerPrefs = (nextLang: SupportedLang, nextUnit: UnitSystem, nextTz: string) => {
    if (!localStorage.getItem('shipflow_customer_session')) return;
    void apiRequest('/api/v1/auth/me/preferences', {
      method: 'PUT',
      body: JSON.stringify({
        preferredLanguage: nextLang,
        preferredUnitSystem: nextUnit,
        preferredTimeZoneId: nextTz,
      }),
    }).catch(() => undefined);
  };

  const t = (key: string) => DICT[lang]?.[key] ?? DICT.en[key] ?? key;

  const formatWeight = (weightKg: number) =>
    unitSystem === 'IMPERIAL'
      ? `${(weightKg * 2.20462).toFixed(2)} lb`
      : `${weightKg.toFixed(3)} kg`;

  const formatDateTime = (isoUtc: string) => {
    try {
      return new Intl.DateTimeFormat(lang, { dateStyle: 'medium', timeStyle: 'short', timeZone }).format(new Date(isoUtc));
    } catch {
      return new Date(isoUtc).toLocaleString();
    }
  };

  return (
    <GlobalContext.Provider
      value={{
        lang,
        setLang: (l, sync = true) => {
          setLangState(l);
          if (sync) persistServerPrefs(l, unitSystem, timeZone);
        },
        dir,
        theme,
        toggleTheme: () => setTheme((prev) => (prev === 'light' ? 'dark' : 'light')),
        unitSystem,
        setUnitSystem: (u, sync = true) => {
          setUnitState(u);
          if (sync) persistServerPrefs(lang, u, timeZone);
        },
        timeZone,
        setTimeZone: (tz, sync = true) => {
          setTzState(tz);
          if (sync) persistServerPrefs(lang, unitSystem, tz);
        },
        t,
        formatWeight,
        formatDateTime,
      }}
    >
      {children}
    </GlobalContext.Provider>
  );
}

export function useGlobal(): GlobalContextValue {
  const ctx = useContext(GlobalContext);
  if (!ctx) throw new Error('useGlobal must be used inside GlobalProvider');
  return ctx;
}

export function GlobalControls() {
  const { lang, setLang, theme, toggleTheme, unitSystem, setUnitSystem, timeZone, setTimeZone, t } = useGlobal();
  return (
    <div className="sf-row">
      <select aria-label="Language" className="sf-select" style={{ width: 'auto', padding: '0.28rem 0.45rem' }} value={lang} onChange={(e) => setLang(e.target.value as SupportedLang)}>
        {LANG_OPTIONS.map((o) => <option key={o.code} value={o.code}>{o.label}</option>)}
      </select>
      <select aria-label="Unit System" className="sf-select" style={{ width: 'auto', padding: '0.28rem 0.45rem' }} value={unitSystem} onChange={(e) => setUnitSystem(e.target.value as UnitSystem)}>
        <option value="METRIC">kg / cm</option>
        <option value="IMPERIAL">lb / in</option>
      </select>
      <select aria-label="Timezone" className="sf-select" style={{ width: 'auto', padding: '0.28rem 0.45rem' }} value={timeZone} onChange={(e) => setTimeZone(e.target.value)}>
        {TIMEZONE_OPTIONS.map((tz) => <option key={tz} value={tz}>{tz}</option>)}
      </select>
      <button type="button" className="sf-btn sf-btn-secondary sf-btn-sm" onClick={toggleTheme}>
        {theme === 'dark' ? t('light') : t('dark')}
      </button>
    </div>
  );
}
