import { createContext, useContext, useEffect, useState, type ReactNode } from 'react';

export type SupportedLang = 'en' | 'es' | 'fr' | 'de' | 'ar' | 'hi';
export type UnitSystem = 'METRIC' | 'IMPERIAL';
export type ThemeMode = 'light' | 'dark';

export const LANG_OPTIONS: { code: SupportedLang; label: string; rtl?: boolean }[] = [
  { code: 'en', label: 'English' },
  { code: 'es', label: 'Español' },
  { code: 'fr', label: 'Français' },
  { code: 'de', label: 'Deutsch' },
  { code: 'ar', label: 'العربية (RTL)', rtl: true },
  { code: 'hi', label: 'हिन्दी' },
];

export const TIMEZONE_OPTIONS = [
  'UTC',
  'America/New_York',
  'America/Chicago',
  'Europe/London',
  'Europe/Berlin',
  'Asia/Dubai',
  'Asia/Kolkata',
  'Asia/Singapore',
];

const TRANSLATIONS: Record<SupportedLang, Record<string, string>> = {
  en: {
    analytics: 'Analytics',
    companies: 'Companies & Tenants',
    plans: 'Subscription Plans',
    health: 'System Health',
    tickets: 'Support Tickets',
    logout: 'Logout',
    platformScope: 'Global Platform Scope',
    dark: 'Dark',
    light: 'Light',
  },
  es: {
    analytics: 'Analítica',
    companies: 'Empresas y Clientes',
    plans: 'Planes de Suscripción',
    health: 'Salud del Sistema',
    tickets: 'Tickets de Soporte',
    logout: 'Cerrar sesión',
    platformScope: 'Plataforma Global',
    dark: 'Oscuro',
    light: 'Claro',
  },
  fr: {
    analytics: 'Analytique',
    companies: 'Entreprises',
    plans: 'Abonnements',
    health: 'Santé du Système',
    tickets: 'Tickets Support',
    logout: 'Déconnexion',
    platformScope: 'Plateforme Mondiale',
    dark: 'Sombre',
    light: 'Clair',
  },
  de: {
    analytics: 'Analytik',
    companies: 'Unternehmen & Mandanten',
    plans: 'Abonnementpläne',
    health: 'Systemzustand',
    tickets: 'Support-Tickets',
    logout: 'Abmelden',
    platformScope: 'Globale Plattform',
    dark: 'Dunkel',
    light: 'Hell',
  },
  ar: {
    analytics: 'التحليلات',
    companies: 'الشركات والمستأجرون',
    plans: 'خطط الاشتراك',
    health: 'صحة النظام',
    tickets: 'تذاكر الدعم',
    logout: 'تسجيل الخروج',
    platformScope: 'نطاق المنصة العالمية',
    dark: 'داكن',
    light: 'فاتح',
  },
  hi: {
    analytics: 'विश्लेषण',
    companies: 'कंपनियाँ',
    plans: 'सदस्यता योजनाएँ',
    health: 'सिस्टम स्वास्थ्य',
    tickets: 'सहायता टिकट',
    logout: 'लॉग आउट',
    platformScope: 'वैश्विक प्लेटफ़ॉर्म',
    dark: 'डार्क',
    light: 'लाइट',
  },
};

interface GlobalContextValue {
  lang: SupportedLang;
  setLang: (lang: SupportedLang) => void;
  dir: 'ltr' | 'rtl';
  theme: ThemeMode;
  toggleTheme: () => void;
  timeZone: string;
  setTimeZone: (tz: string) => void;
  t: (key: string) => string;
  formatDateTime: (isoUtc: string) => string;
}

const GlobalContext = createContext<GlobalContextValue | null>(null);

export function GlobalProvider({ children }: { children: ReactNode }) {
  const [lang, setLang] = useState<SupportedLang>(() => (localStorage.getItem('sf_sa_lang') as SupportedLang) || 'en');
  const [theme, setTheme] = useState<ThemeMode>(() => (localStorage.getItem('sf_sa_theme') as ThemeMode) || 'light');
  const [timeZone, setTimeZone] = useState<string>(() => localStorage.getItem('sf_sa_tz') || 'UTC');

  const dir: 'ltr' | 'rtl' = lang === 'ar' ? 'rtl' : 'ltr';

  useEffect(() => {
    localStorage.setItem('sf_sa_lang', lang);
    document.documentElement.lang = lang;
    document.documentElement.dir = dir;
  }, [lang, dir]);

  useEffect(() => {
    localStorage.setItem('sf_sa_theme', theme);
    document.documentElement.setAttribute('data-theme', theme);
  }, [theme]);

  useEffect(() => {
    localStorage.setItem('sf_sa_tz', timeZone);
  }, [timeZone]);

  const t = (key: string) => TRANSLATIONS[lang]?.[key] ?? TRANSLATIONS.en[key] ?? key;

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
        setLang,
        dir,
        theme,
        toggleTheme: () => setTheme((prev) => (prev === 'light' ? 'dark' : 'light')),
        timeZone,
        setTimeZone,
        t,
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
  const { lang, setLang, theme, toggleTheme, timeZone, setTimeZone, t } = useGlobal();
  return (
    <div className="sf-row">
      <select aria-label="Language" className="sf-select" style={{ width: 'auto', padding: '0.28rem 0.5rem' }} value={lang} onChange={(e) => setLang(e.target.value as SupportedLang)}>
        {LANG_OPTIONS.map((o) => <option key={o.code} value={o.code}>{o.label}</option>)}
      </select>
      <select aria-label="Timezone" className="sf-select" style={{ width: 'auto', padding: '0.28rem 0.5rem' }} value={timeZone} onChange={(e) => setTimeZone(e.target.value)}>
        {TIMEZONE_OPTIONS.map((tz) => <option key={tz} value={tz}>{tz}</option>)}
      </select>
      <button type="button" className="sf-btn sf-btn-secondary sf-btn-sm" onClick={toggleTheme}>
        {theme === 'dark' ? t('light') : t('dark')}
      </button>
    </div>
  );
}
