import {
  AppSettings,
  DEFAULT_SETTINGS,
  DeviceBatteryInfo,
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
  | { type: 'lowBatteryAlert'; payload: DeviceBatteryInfo }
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

export function createBrowserPreviewSnapshot(settings: AppSettings = DEFAULT_SETTINGS): DeviceSnapshotPayload {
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
        note: '电量低于 20%，建议及时充电',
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
        lastUpdated: now,
      },
      {
        id: 'preview:enco_free4',
        name: 'OPPO Enco Free4',
        modelSubtitle: 'Bluetooth Audio (HFP)',
        imageKey: 'enco_free4',
        kind: 'headset',
        connection: 'bluetooth',
        protocol: 'Bluetooth HFP',
        batteryPercent: 90,
        isCharging: false,
        isOnline: true,
        isSleeping: false,
        isEstimated: false,
        note: '蓝牙音频实时电量',
        lastUpdated: now,
      },
    ],
  };
}
