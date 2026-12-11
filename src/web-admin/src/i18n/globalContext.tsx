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
  'America/Chicago',
  'Europe/London',
  'Europe/Berlin',
  'Asia/Dubai',
  'Asia/Kolkata',
  'Asia/Singapore',
];

const DICT: Record<SupportedLang, Record<string, string>> = {
  en: { dashboard: 'Dashboard', globalHub: 'Global, FX & API', logout: 'Logout', alerts: 'Alerts', dark: 'Dark', light: 'Light' },
  es: { dashboard: 'Panel', globalHub: 'Global, FX y API', logout: 'Salir', alerts: 'Alertas', dark: 'Oscuro', light: 'Claro' },
  fr: { dashboard: 'Tableau', globalHub: 'Global, FX & API', logout: 'Déconnexion', alerts: 'Alertes', dark: 'Sombre', light: 'Clair' },
  de: { dashboard: 'Übersicht', globalHub: 'Global, FX & API', logout: 'Abmelden', alerts: 'Meldungen', dark: 'Dunkel', light: 'Hell' },
  ar: { dashboard: 'لوحة التحكم', globalHub: 'العالمية والعملات و API', logout: 'خروج', alerts: 'التنبيهات', dark: 'داكن', light: 'فاتح' },
  hi: { dashboard: 'डैशबोर्ड', globalHub: 'ग्लोबल, FX और API', logout: 'लॉग आउट', alerts: 'अलर्ट', dark: 'डार्क', light: 'लाइट' },
};

interface GlobalContextValue {
  lang: SupportedLang;
  setLang: (lang: SupportedLang) => void;
  dir: 'ltr' | 'rtl';
  theme: ThemeMode;
  toggleTheme: () => void;
  unitSystem: UnitSystem;
  setUnitSystem: (u: UnitSystem) => void;
  timeZone: string;
  setTimeZone: (tz: string) => void;
  t: (key: string) => string;
  formatWeight: (weightKg: number) => string;
  formatDateTime: (isoUtc: string) => string;
}

const GlobalContext = createContext<GlobalContextValue | null>(null);

export function GlobalProvider({ children }: { children: ReactNode }) {
  const [lang, setLangState] = useState<SupportedLang>(() => (localStorage.getItem('sf_adm_lang') as SupportedLang) || 'en');
  const [theme, setTheme] = useState<ThemeMode>(() => (localStorage.getItem('sf_adm_theme') as ThemeMode) || 'light');
  const [unitSystem, setUnitState] = useState<UnitSystem>(() => (localStorage.getItem('sf_adm_unit') as UnitSystem) || 'METRIC');
  const [timeZone, setTzState] = useState<string>(() => localStorage.getItem('sf_adm_tz') || 'UTC');

  const dir: 'ltr' | 'rtl' = lang === 'ar' ? 'rtl' : 'ltr';

  useEffect(() => {
    localStorage.setItem('sf_adm_lang', lang);
    document.documentElement.lang = lang;
    document.documentElement.dir = dir;
  }, [lang, dir]);

  useEffect(() => {
    localStorage.setItem('sf_adm_theme', theme);
    document.documentElement.setAttribute('data-theme', theme);
  }, [theme]);

  useEffect(() => {
    localStorage.setItem('sf_adm_unit', unitSystem);
  }, [unitSystem]);

  useEffect(() => {
    localStorage.setItem('sf_adm_tz', timeZone);
  }, [timeZone]);

  const syncServer = (l: SupportedLang, u: UnitSystem, tz: string) => {
    if (!localStorage.getItem('shipflow_admin_session')) return;
    void apiRequest('/api/v1/auth/me/preferences', {
      method: 'PUT',
      body: JSON.stringify({ preferredLanguage: l, preferredUnitSystem: u, preferredTimeZoneId: tz }),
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
        setLang: (l) => { setLangState(l); syncServer(l, unitSystem, timeZone); },
        dir,
        theme,
        toggleTheme: () => setTheme((prev) => (prev === 'light' ? 'dark' : 'light')),
        unitSystem,
        setUnitSystem: (u) => { setUnitState(u); syncServer(lang, u, timeZone); },
        timeZone,
        setTimeZone: (tz) => { setTzState(tz); syncServer(lang, unitSystem, tz); },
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
