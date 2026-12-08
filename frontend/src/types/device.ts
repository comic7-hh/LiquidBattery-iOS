export type DeviceKind =
  | 'mouse'
  | 'keyboard'
  | 'gamepad'
  | 'headset'
  | 'earbuds'
  | 'laptop'
  | 'speaker'
  | 'mic'
  | 'other';

export type ConnectionKind = 'usb24g' | 'usbWired' | 'bluetooth' | 'xinput' | 'internal';
export type ThemeMode = 'system' | 'light' | 'dark';
export type GlassStyle = 'liquid-glass' | 'classic-frost';
export type ViewMode = 'grid' | 'list';

export interface DeviceBatteryInfo {
  id: string;
  name: string;
  modelSubtitle?: string | null;
  customName?: string | null;
  imageKey?: string | null;
  customImage?: string | null;
  customColor?: string | null;
  kind: DeviceKind;
  connection: ConnectionKind;
  protocol: string;
  batteryPercent: number | null;
  isCharging: boolean;
  isOnline: boolean;
  isSleeping: boolean;
  isEstimated: boolean;
  excludeFromTray?: boolean;
  isHidden?: boolean;
  voltageMv?: number | null;
  vendorId?: string | null;
  productId?: string | null;
  note?: string | null;
  lastUpdated: number;
  isDemo?: boolean;
  estimatedFullHours?: number | null;
  estimatedRemainingMinutes?: number | null;
  activeBurnRatePerHour?: number | null;
  historyPointCount?: number;
}

export interface UnsupportedDeviceInfo {
  id: string;
  name: string;
  manufacturer?: string | null;
  vendorId?: string | null;
  productId?: string | null;
  usagePage?: string | null;
  category: 'unknown24g' | 'wired' | 'bluetooth' | 'other';
  reason: string;
}

export interface BatteryHistoryPoint {
  t: number;
  p: number;
  c: boolean;
}

export interface DeviceHistoryPayload {
  deviceId: string;
  points: BatteryHistoryPoint[];
  estimatedFullHours?: number | null;
  estimatedRemainingMinutes?: number | null;
  activeBurnRatePerHour?: number | null;
  lastFullChargeAt?: number | null;
}

export interface BatteryNotificationEvent {
  eventKind: 'low_one_hour' | 'charge_start' | 'charge_full';
  title: string;
  message: string;
  device: DeviceBatteryInfo;
}

export interface AppSettings {
  themeMode: ThemeMode;
  accentColor: string;
  glassStyle: GlassStyle;
  viewMode: ViewMode;
  useRealDeviceImages: boolean;
  refreshIntervalSeconds: number;
  lowBatteryThreshold: number;
  lowBatteryAlertEnabled: boolean;
  notifyLowOneHour: boolean;
  notifyChargeStart: boolean;
  notifyChargeFull: boolean;
  soundEnabled: boolean;
  hoverPeekEnabled: boolean;
  showSystemBattery: boolean;
  demoMode: boolean;
  autoStart: boolean;
  globalHotkeyEnabled: boolean;
  lowMemoryAutoDispose: boolean;
  idleDisposeSeconds: number;
  liveDesktopRefraction: boolean;
  customNames: Record<string, string>;
  customKinds: Record<string, string>;
  customImages: Record<string, string>;
  customColors: Record<string, string>;
  hiddenDeviceIds: string[];
  trayIgnoredDeviceIds: string[];
}

export interface DeviceSnapshotPayload {
  devices: DeviceBatteryInfo[];
  hiddenDevices: DeviceBatteryInfo[];
  unsupportedDevices: UnsupportedDeviceInfo[];
  updatedAt: number;
  systemDarkMode: boolean;
  settings: AppSettings;
}

export interface HidDeviceSnapshot {
  vendorId: string;
  productId: string;
  manufacturer: string;
  product: string;
  usagePage: string;
  usage: string;
  inputLength: number;
  outputLength: number;
  featureLength: number;
  path: string;
  matchedProvider?: string | null;
}

export interface PopupShowPayload {
  backdrop?: string | null;
  systemDarkMode: boolean;
  timestamp: number;
}

export const APPLE_ACCENT_PALETTE: { hex: string; label: string }[] = [
  { hex: '#0A84FF', label: '深海蓝' },
  { hex: '#BF5AF2', label: '紫罗兰' },
  { hex: '#FF375F', label: '珊瑚粉' },
  { hex: '#FF9F0A', label: '琥珀橙' },
  { hex: '#30D158', label: '生机绿' },
  { hex: '#64D2FF', label: '晴空青' },
  { hex: '#8E8E93', label: '钛金灰' },
];

export const DEFAULT_SETTINGS: AppSettings = {
  themeMode: 'system',
  accentColor: '#0A84FF',
  glassStyle: 'liquid-glass',
  viewMode: 'grid',
  useRealDeviceImages: true,
  refreshIntervalSeconds: 30,
  lowBatteryThreshold: 20,
  lowBatteryAlertEnabled: true,
  notifyLowOneHour: true,
  notifyChargeStart: true,
  notifyChargeFull: true,
  soundEnabled: true,
  hoverPeekEnabled: true,
  showSystemBattery: false,
  demoMode: false,
  autoStart: true,
  globalHotkeyEnabled: true,
  lowMemoryAutoDispose: false,
  idleDisposeSeconds: 600,
  liveDesktopRefraction: true,
  customNames: {},
  customKinds: {},
  customImages: {},
  customColors: {},
  hiddenDeviceIds: [],
  trayIgnoredDeviceIds: [],
};

export function formatMinutesCompact(minutes: number | null | undefined): string | null {
  if (!minutes || minutes <= 0) return null;
  if (minutes < 60) return `${Math.round(minutes)}m`;
  const hrs = minutes / 60;
  if (hrs < 10) return `${hrs.toFixed(1)}h`;
  return `${Math.round(hrs)}h`;
}

export function formatHoursLabel(hours: number | null | undefined): string | null {
  if (!hours || hours <= 0) return null;
  if (hours >= 24) {
    const days = hours / 24;
    if (days >= 2) return `${Math.round(hours)}h · 约${days.toFixed(1)}天`;
  }
  return `约 ${hours.toFixed(1)} 小时`;
}
