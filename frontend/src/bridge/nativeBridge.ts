import {
  AppSettings,
  BatteryHistoryPoint,
  BatteryNotificationEvent,
  DEFAULT_SETTINGS,
  DeviceHistoryPayload,
  DeviceSnapshotPayload,
  HidDeviceSnapshot,
  PopupShowPayload,
} from '../types/device';

declare global {
  interface Window {
    chrome?: {
      webview?: {
        postMessage: (msg: string) => void;
        addEventListener: (type: 'message', listener: (ev: { data: unknown }) => void) => void;
        removeEventListener: (type: 'message', listener: (ev: { data: unknown }) => void) => void;
      };
    };
  }
}

export type HostMessage =
  | { type: 'stateUpdate'; payload: DeviceSnapshotPayload }
  | { type: 'popupShow'; payload: PopupShowPayload }
  | { type: 'popupHide'; payload: { timestamp: number } }
  | { type: 'batteryNotification'; payload: BatteryNotificationEvent }
  | { type: 'deviceHistory'; payload: DeviceHistoryPayload }
  | { type: 'hidReport'; payload: HidDeviceSnapshot[] };

export function isWebViewHost(): boolean {
  return Boolean(window.chrome?.webview);
}

export function postToHost(type: string, payload?: unknown): void {
  if (window.chrome?.webview) {
    window.chrome.webview.postMessage(JSON.stringify({ type, payload }));
  }
}

export function subscribeHostMessages(handler: (msg: HostMessage) => void): () => void {
  const webview = window.chrome?.webview;
  if (!webview) {
    return () => {};
  }

  const listener = (ev: { data: unknown }) => {
    try {
      const parsed = typeof ev.data === 'string' ? JSON.parse(ev.data) : ev.data;
      if (parsed && typeof parsed.type === 'string') {
        handler(parsed as HostMessage);
      }
    } catch {
      // Ignore malformed message
    }
  };

  webview.addEventListener('message', listener);
  return () => webview.removeEventListener('message', listener);
}

export function createPreviewHistory(
  deviceId: string,
  currentPct: number | null,
  isCharging: boolean,
): DeviceHistoryPayload {
  const nowSec = Math.floor(Date.now() / 1000);
  const pct = currentPct ?? 78;
  const fullHours = deviceId.includes('gpw')
    ? 72
    : deviceId.includes('aula')
      ? 96
      : deviceId.includes('vader')
        ? 16
        : 9.5;
  const burnRate = Number((100 / fullHours).toFixed(2));
  const points: BatteryHistoryPoint[] = [];

  for (let h = 24; h >= 0; h--) {
    const t = nowSec - h * 3600;
    const chg = isCharging && h <= 2;
    let p: number;
    if (chg) {
      p = Math.max(30, Math.min(100, pct - (2 - h) * 16));
    } else {
      const drift = Math.round(h * Math.min(burnRate * 0.72, 1.9));
      p = Math.max(8, Math.min(100, pct + drift));
    }
    points.push({ t, p, c: chg });
  }

  return {
    deviceId,
    points,
    estimatedFullHours: fullHours,
    estimatedRemainingMinutes: isCharging ? null : Math.round((pct / burnRate) * 60),
    activeBurnRatePerHour: burnRate,
    lastFullChargeAt: nowSec - 16 * 3600,
  };
}

export function createBrowserPreviewSnapshot(
  settings: AppSettings = DEFAULT_SETTINGS,
): DeviceSnapshotPayload {
  const now = Date.now();
  return {
    updatedAt: now,
    systemDarkMode: true,
    settings,
    devices: [
      {
        id: 'preview:gpw2',
        name: '罗技 GPW 2',
        modelSubtitle: 'PRO X Wireless',
        imageKey: 'gpw2',
        kind: 'mouse',
        connection: 'usb24g',
        protocol: 'HID++ 2.0 · Voltage',
        batteryPercent: 84,
        isCharging: false,
        isOnline: true,
        isSleeping: false,
        isEstimated: true,
        voltageMv: 4042,
        vendorId: '046D',
        productId: 'C547',
        note: '电芯电压 4042 mV',
        estimatedFullHours: 72,
        estimatedRemainingMinutes: 3628,
        activeBurnRatePerHour: 1.39,
        historyPointCount: 25,
        lastUpdated: now,
      },
      {
        id: 'preview:aula_f87',
        name: '狼蛛 F87 Pro',
        modelSubtitle: 'CompX 2.4G Receiver',
        imageKey: 'aula_f87',
        kind: 'keyboard',
        connection: 'usb24g',
        protocol: 'CompX 2.4G (0x13)',
        batteryPercent: 100,
        isCharging: true,
        isOnline: true,
        isSleeping: false,
        isEstimated: false,
        vendorId: '3554',
        productId: 'FA09',
        note: '正在通过 USB-C 充电',
        estimatedFullHours: 96,
        activeBurnRatePerHour: 1.04,
        historyPointCount: 25,
        lastUpdated: now,
      },
      {
        id: 'preview:atk_a9',
        name: 'ATK 蜻蜓 A9 Plus',
        modelSubtitle: 'NearLink 2.4G Dongle',
        imageKey: 'atk_a9',
        kind: 'mouse',
        connection: 'usb24g',
        protocol: 'ATK NearLink HID',
        batteryPercent: 18,
        isCharging: false,
        isOnline: true,
        isSleeping: false,
        isEstimated: false,
        voltageMv: 3672,
        vendorId: '373B',
        productId: '10C9',
        note: '电量预计约 1 小时后耗尽，建议尽快充电',
        estimatedFullHours: 58,
        estimatedRemainingMinutes: 58,
        activeBurnRatePerHour: 1.72,
        historyPointCount: 25,
        lastUpdated: now,
      },
      {
        id: 'preview:vader4',
        name: '飞智黑武士 4 Pro',
        modelSubtitle: 'Flydigi VADER4 · 2.4G',
        imageKey: 'vader4',
        kind: 'gamepad',
        connection: 'usb24g',
        protocol: 'XInput 2.4G',
        batteryPercent: 68,
        isCharging: false,
        isOnline: true,
        isSleeping: false,
        isEstimated: true,
        vendorId: '045E',
        productId: '028E',
        note: '2.4G 无线手柄已连接',
        estimatedFullHours: 16,
        estimatedRemainingMinutes: 650,
        activeBurnRatePerHour: 6.25,
        historyPointCount: 25,
        lastUpdated: now,
      },
      {
        id: 'preview:enco_free4',
        name: 'OPPO Enco Free4',
        modelSubtitle: 'Bluetooth Audio (HFP)',
        imageKey: 'enco_free4',
        kind: 'earbuds',
        connection: 'bluetooth',
        protocol: 'Bluetooth HFP',
        batteryPercent: 90,
        isCharging: false,
        isOnline: true,
        isSleeping: false,
        isEstimated: false,
        note: '蓝牙音频实时电量',
        estimatedFullHours: 8.5,
        estimatedRemainingMinutes: 459,
        activeBurnRatePerHour: 11.76,
        historyPointCount: 25,
        lastUpdated: now,
      },
    ],
    hiddenDevices: [
      {
        id: 'preview:hidden_mx',
        name: 'MX Mechanical Mini',
        modelSubtitle: 'Bluetooth LE (GATT)',
        kind: 'keyboard',
        connection: 'bluetooth',
        protocol: 'BLE GATT 0x180F',
        batteryPercent: 74,
        isCharging: false,
        isOnline: false,
        isSleeping: false,
        isEstimated: false,
        isHidden: true,
        lastUpdated: now - 3600_000,
      },
    ],
    unsupportedDevices: [
      {
        id: 'unsup:preview:24g',
        name: '2.4G Wireless Gaming Dongle',
        manufacturer: 'Generic RF',
        vendorId: '248A',
        productId: '8367',
        usagePage: '0xFFA0',
        category: 'unknown24g',
        reason: '发现 2.4G / 私有协议接收器，当前尚未适配该型号的私有电量报文',
      },
      {
        id: 'unsup:preview:wired',
        name: 'USB-C Wired Mechanical Keyboard',
        manufacturer: 'Standard HID',
        vendorId: '258A',
        productId: '010C',
        usagePage: '0x0001',
        category: 'wired',
        reason: '标准 USB HID 有线外设，硬件未向系统暴露电池电量接口',
      },
    ],
  };
}
