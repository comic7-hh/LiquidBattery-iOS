export type DeviceKind = 'mouse' | 'keyboard' | 'gamepad' | 'headset' | 'laptop' | 'other';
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
  kind: DeviceKind;
  connection: ConnectionKind;
  protocol: string;
  batteryPercent: number | null;
  isCharging: boolean;
  isOnline: boolean;
  isSleeping: boolean;
  isEstimated: boolean;
  voltageMv?: number | null;
  vendorId?: string | null;
  productId?: string | null;
  note?: string | null;
  lastUpdated: number;
  isDemo?: boolean;
}

export interface AppSettings {
  themeMode: ThemeMode;
  glassStyle: GlassStyle;
  viewMode: ViewMode;
  useRealDeviceImages: boolean;
  refreshIntervalSeconds: number;
  lowBatteryThreshold: number;
  lowBatteryAlertEnabled: boolean;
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
}

export interface DeviceSnapshotPayload {
  devices: DeviceBatteryInfo[];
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

export const DEFAULT_SETTINGS: AppSettings = {
  themeMode: 'system',
  glassStyle: 'liquid-glass',
  viewMode: 'grid',
  useRealDeviceImages: true,
  refreshIntervalSeconds: 30,
  lowBatteryThreshold: 20,
  lowBatteryAlertEnabled: true,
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
};
