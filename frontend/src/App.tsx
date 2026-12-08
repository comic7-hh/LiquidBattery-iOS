import React, { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { AnimatePresence, LayoutGroup, motion } from 'framer-motion';
import { usePointerSpecular } from './hooks/usePointerSpecular';
import {
  Image as ImageIcon,
  Layers,
  LayoutGrid,
  List,
  RefreshCw,
  Settings,
  Usb,
  X,
} from 'lucide-react';
import {
  AppSettings,
  BatteryNotificationEvent,
  DEFAULT_SETTINGS,
  DeviceBatteryInfo,
  DeviceHistoryPayload,
  DeviceKind,
  HidDeviceSnapshot,
  UnsupportedDeviceInfo,
  ViewMode,
} from './types/device';
import {
  createBrowserPreviewSnapshot,
  createPreviewHistory,
  isWebViewHost,
  postToHost,
  subscribeHostMessages,
} from './bridge/nativeBridge';
import { DeviceGridCard } from './components/DeviceGridCard';
import { DeviceListRow } from './components/DeviceListRow';
import { DeviceDetailSheet } from './components/DeviceDetailSheet';
import { SettingsSheet } from './components/SettingsSheet';
import { AllDevicesSheet } from './components/AllDevicesSheet';
import { HidInspectorSheet } from './components/HidInspectorSheet';
import { IosSpinner, LiquidCapsuleButton, LiquidSegmentedControl } from './components/IosControls';
import { LowBatteryBanner } from './components/LowBatteryBanner';

type ActiveRoute = 'home' | 'detail' | 'all-devices' | 'settings' | 'inspector';

export function App() {
  const inHost = useMemo(() => isWebViewHost(), []);
  const shotPreset = useMemo(() => {
    if (inHost) return null;
    return new URLSearchParams(window.location.search).get('shot');
  }, [inHost]);

  const initialPreview = useMemo(() => {
    if (inHost) return null;
    const snap = createBrowserPreviewSnapshot();
    if (shotPreset === 'light-list') {
      snap.systemDarkMode = false;
      snap.settings = {
        ...snap.settings,
        themeMode: 'light',
        viewMode: 'list',
        useRealDeviceImages: true,
        accentColor: '#0A84FF',
      };
    } else if (shotPreset === 'dark-icons') {
      snap.systemDarkMode = true;
      snap.settings = {
        ...snap.settings,
        themeMode: 'dark',
        viewMode: 'grid',
        useRealDeviceImages: false,
        accentColor: '#BF5AF2',
      };
    } else if (shotPreset === 'light-detail') {
      snap.systemDarkMode = false;
      snap.settings = { ...snap.settings, themeMode: 'light', accentColor: '#0A84FF' };
    } else if (shotPreset === 'dark-settings') {
      snap.systemDarkMode = true;
      snap.settings = { ...snap.settings, themeMode: 'dark', accentColor: '#BF5AF2' };
    } else if (shotPreset === 'all-devices') {
      snap.systemDarkMode = true;
      snap.settings = { ...snap.settings, themeMode: 'dark', accentColor: '#0A84FF' };
    }
    return snap;
  }, [inHost, shotPreset]);

  const [devices, setDevices] = useState<DeviceBatteryInfo[]>(initialPreview?.devices ?? []);
  const [hiddenDevices, setHiddenDevices] = useState<DeviceBatteryInfo[]>(
    initialPreview?.hiddenDevices ?? [],
  );
  const [unsupportedDevices, setUnsupportedDevices] = useState<UnsupportedDeviceInfo[]>(
    initialPreview?.unsupportedDevices ?? [],
  );
  const [settings, setSettings] = useState<AppSettings>(initialPreview?.settings ?? DEFAULT_SETTINGS);
  const [systemDarkMode, setSystemDarkMode] = useState<boolean>(
    initialPreview?.systemDarkMode ?? true,
  );
  const [updatedAt, setUpdatedAt] = useState<number>(initialPreview?.updatedAt ?? Date.now());

  const [isVisible, setIsVisible] = useState<boolean>(!inHost);
  const [isRefreshing, setIsRefreshing] = useState<boolean>(false);
  const [route, setRoute] = useState<ActiveRoute>(
    shotPreset === 'light-detail'
      ? 'detail'
      : shotPreset === 'dark-settings'
        ? 'settings'
        : shotPreset === 'all-devices'
          ? 'all-devices'
          : 'home',
  );
  const [selectedDeviceId, setSelectedDeviceId] = useState<string | null>(
    shotPreset === 'light-detail' ? 'preview:gpw2' : null,
  );
  const [historyMap, setHistoryMap] = useState<Record<string, DeviceHistoryPayload>>(() => {
    const initial: Record<string, DeviceHistoryPayload> = {};
    if (shotPreset === 'light-detail') {
      initial['preview:gpw2'] = createPreviewHistory('preview:gpw2', 84, false);
    }
    return initial;
  });
  const [bannerEvent, setBannerEvent] = useState<BatteryNotificationEvent | null>(null);
  const [hidEntries, setHidEntries] = useState<HidDeviceSnapshot[]>([]);
  const [hidLoading, setHidLoading] = useState<boolean>(false);

  const bannerTimerRef = useRef<number | null>(null);
  const hideTimerRef = useRef<number | null>(null);
  const shellSpecular = usePointerSpecular<HTMLDivElement>();

  const isDark =
    settings.themeMode === 'dark' || (settings.themeMode === 'system' && systemDarkMode);

  const selectedDevice = useMemo(
    () => devices.find((d) => d.id === selectedDeviceId) ?? null,
    [devices, selectedDeviceId],
  );

  // Sync user-chosen global accent color into CSS variables
  useEffect(() => {
    const accent = settings.accentColor || '#0A84FF';
    document.documentElement.style.setProperty('--ios-accent', accent);
  }, [settings.accentColor]);

  useEffect(() => {
    if (!inHost) return;

    const unsub = subscribeHostMessages((msg) => {
      switch (msg.type) {
        case 'stateUpdate':
          setDevices(msg.payload.devices ?? []);
          setHiddenDevices(msg.payload.hiddenDevices ?? []);
          setUnsupportedDevices(msg.payload.unsupportedDevices ?? []);
          setSettings(msg.payload.settings ?? DEFAULT_SETTINGS);
          setSystemDarkMode(Boolean(msg.payload.systemDarkMode));
          setUpdatedAt(msg.payload.updatedAt ?? Date.now());
          setIsRefreshing(false);
          break;

        case 'popupShow':
          if (hideTimerRef.current) {
            window.clearTimeout(hideTimerRef.current);
            hideTimerRef.current = null;
          }
          setSystemDarkMode(Boolean(msg.payload.systemDarkMode));
          setIsVisible(true);
          break;

        case 'popupHide':
          setIsVisible(false);
          if (hideTimerRef.current) window.clearTimeout(hideTimerRef.current);
          // Match snappy 85ms native hide without fading DOM to blank
          hideTimerRef.current = window.setTimeout(() => {
            setRoute('home');
            postToHost('hideWindowDone');
          }, 85);
          break;

        case 'batteryNotification':
          setBannerEvent(msg.payload);
          if (bannerTimerRef.current) window.clearTimeout(bannerTimerRef.current);
          bannerTimerRef.current = window.setTimeout(() => setBannerEvent(null), 4500);
          break;

        case 'deviceHistory':
          if (msg.payload?.deviceId) {
            setHistoryMap((prev) => ({ ...prev, [msg.payload.deviceId]: msg.payload }));
          }
          break;

        case 'hidReport':
          setHidEntries(msg.payload ?? []);
          setHidLoading(false);
          break;
      }
    });

    postToHost('ready');
    return () => {
      unsub();
      if (bannerTimerRef.current) window.clearTimeout(bannerTimerRef.current);
      if (hideTimerRef.current) window.clearTimeout(hideTimerRef.current);
    };
  }, [inHost]);

  useEffect(() => {
    const onKeyDown = (e: KeyboardEvent) => {
      if (e.key !== 'Escape') return;
      if (route === 'inspector') setRoute('settings');
      else if (route !== 'home') setRoute('home');
      else if (inHost) postToHost('requestHide');
    };
    window.addEventListener('keydown', onKeyDown);
    return () => window.removeEventListener('keydown', onKeyDown);
  }, [route, inHost]);

  const handleRefresh = useCallback(() => {
    setIsRefreshing(true);
    if (inHost) {
      postToHost('refresh');
    } else {
      window.setTimeout(() => {
        setUpdatedAt(Date.now());
        setIsRefreshing(false);
      }, 350);
    }
  }, [inHost]);

  const handlePatchSettings = useCallback(
    (patch: Partial<AppSettings>) => {
      setSettings((prev) => ({ ...prev, ...patch }));
      if (inHost) {
        postToHost('updateSettings', patch);
      }
    },
    [inHost],
  );

  const handleRequestHistory = useCallback(
    (id: string) => {
      if (inHost) {
        postToHost('getHistory', { id });
      } else {
        const d = devices.find((item) => item.id === id);
        setHistoryMap((prev) => ({
          ...prev,
          [id]: createPreviewHistory(id, d?.batteryPercent ?? 75, Boolean(d?.isCharging)),
        }));
      }
    },
    [inHost, devices],
  );

  const handleSaveDeviceMeta = useCallback(
    (payload: {
      id: string;
      name: string;
      kind: DeviceKind;
      customImage?: string | null;
      customColor?: string | null;
      excludeFromTray?: boolean;
    }) => {
      setDevices((prev) =>
        prev.map((d) =>
          d.id === payload.id
            ? {
                ...d,
                customName: payload.name || null,
                kind: payload.kind,
                customImage:
                  payload.customImage === undefined ? d.customImage : payload.customImage || null,
                customColor:
                  payload.customColor === undefined ? d.customColor : payload.customColor || null,
                excludeFromTray:
                  payload.excludeFromTray === undefined
                    ? d.excludeFromTray
                    : payload.excludeFromTray,
              }
            : d,
        ),
      );
      if (inHost) {
        postToHost('renameDevice', payload);
      }
    },
    [inHost],
  );

  const handleHideDevice = useCallback(
    (id: string) => {
      const target = devices.find((d) => d.id === id);
      if (target) {
        setDevices((prev) => prev.filter((d) => d.id !== id));
        setHiddenDevices((prev) => [{ ...target, isHidden: true }, ...prev.filter((d) => d.id !== id)]);
      }
      if (inHost) {
        postToHost('hideDevice', { id });
      }
    },
    [devices, inHost],
  );

  const handleRestoreDevice = useCallback(
    (id: string) => {
      const target = hiddenDevices.find((d) => d.id === id);
      if (target) {
        setHiddenDevices((prev) => prev.filter((d) => d.id !== id));
        setDevices((prev) => [...prev, { ...target, isHidden: false }]);
      }
      if (inHost) {
        postToHost('restoreDevice', { id });
      }
    },
    [hiddenDevices, inHost],
  );

  const handlePurgeDevice = useCallback(
    (id: string) => {
      setHiddenDevices((prev) => prev.filter((d) => d.id !== id));
      if (inHost) {
        postToHost('purgeDevice', { id });
      }
    },
    [inHost],
  );

  const handleTestSound = useCallback(
    (kind: 'low_one_hour' | 'charge_start' | 'charge_full') => {
      if (inHost) {
        postToHost('testSound', { kind });
      } else {
        const sample = devices[0];
        if (!sample) return;
        const map = {
          low_one_hour: { title: '预计约 1 小时后耗尽', message: `${sample.name} 剩余约 55 分钟` },
          charge_start: { title: '开始充电', message: `${sample.name} 已接入电源` },
          charge_full: { title: '电量已充满', message: `${sample.name} 已达 100%` },
        };
        setBannerEvent({ eventKind: kind, ...map[kind], device: sample });
        if (bannerTimerRef.current) window.clearTimeout(bannerTimerRef.current);
        bannerTimerRef.current = window.setTimeout(() => setBannerEvent(null), 3500);
      }
    },
    [inHost, devices],
  );

  const handleInspectHid = useCallback(() => {
    setHidLoading(true);
    if (inHost) {
      postToHost('inspectHid');
    } else {
      window.setTimeout(() => setHidLoading(false), 250);
    }
  }, [inHost]);

  const handleSelectDevice = useCallback((device: DeviceBatteryInfo) => {
    setSelectedDeviceId(device.id);
    setRoute('detail');
  }, []);

  const handleQuit = useCallback(() => {
    if (inHost) postToHost('quitApp');
  }, [inHost]);

  const formattedTime = useMemo(() => {
    const d = new Date(updatedAt);
    return d.toLocaleTimeString('zh-CN', { hour: '2-digit', minute: '2-digit', second: '2-digit' });
  }, [updatedAt]);

  const shellClass = `lg-shell ${isDark ? 'theme-dark' : 'theme-light'} ${
    settings.glassStyle === 'liquid-glass' ? 'style-liquid' : 'style-frost'
  } ${!isVisible ? 'lg-stage-hidden' : ''}`;

  const extraDeviceBadge = hiddenDevices.length + unsupportedDevices.length;

  const accentStyle = useMemo(
    () =>
      ({
        '--ios-accent': settings.accentColor || '#0A84FF',
      }) as React.CSSProperties,
    [settings.accentColor],
  );

  return (
    <div
      id="capture-stage"
      style={accentStyle}
      className={`w-full h-full ${
        !inHost
          ? isDark
            ? 'flex items-center justify-center bg-[radial-gradient(ellipse_at_top_right,#1e293b,#0f172a_65%)]'
            : 'flex items-center justify-center bg-[linear-gradient(135deg,#e0f2fe_0%,#f0fdf4_50%,#eef2ff_100%)]'
          : 'bg-transparent'
      }`}
    >
      {/* PERSISTENT MOUNTED SHELL: Never unmounts on hide -> ZERO blank-frame flash on open or close! */}
      <motion.div
        ref={shellSpecular.ref}
        onPointerMove={shellSpecular.onPointerMove}
        onPointerLeave={shellSpecular.onPointerLeave}
        initial={false}
        animate={
          isVisible
            ? {
                scale: 1,
                y: 0,
                opacity: 1,
                transition: { type: 'spring', stiffness: 520, damping: 34, mass: 0.72 },
              }
            : {
                scale: 0.95,
                y: 8,
                opacity: 0.98,
                transition: { duration: 0.08, ease: [0.32, 0.72, 0, 1] },
              }
        }
        className={`${shellClass} ${!inHost ? '!w-[324px] !h-[458px]' : ''} flex flex-col`}
      >
        <div className="lg-pointer-sheen" />

        <LowBatteryBanner event={bannerEvent} onDismiss={() => setBannerEvent(null)} />

        <LayoutGroup>
          <div className="relative z-10 flex-1 flex flex-col overflow-hidden">
            {/* HOME VIEW */}
            <motion.div
              initial={false}
              animate={{
                scale: route === 'home' ? 1 : 0.93,
                opacity: route === 'home' ? 1 : 0.2,
              }}
              transition={{ type: 'spring', stiffness: 380, damping: 32 }}
              style={{ pointerEvents: route === 'home' ? 'auto' : 'none' }}
              className="flex-1 flex flex-col px-3.5 pt-3 pb-2.5 overflow-hidden"
            >
              {/* Compact Top Capsule Header */}
              <div className="flex items-center justify-between mb-2.5">
                <div className="flex items-center gap-1.5 min-w-0">
                  <div className="lg-capsule px-2.5 h-7 inline-flex items-center gap-1.5 shrink-0">
                    <span className="relative flex h-1.5 w-1.5">
                      <span
                        className="animate-ping absolute inline-flex h-full w-full rounded-full opacity-65"
                        style={{ backgroundColor: 'var(--ios-accent)' }}
                      />
                      <span
                        className="relative inline-flex rounded-full h-1.5 w-1.5"
                        style={{ backgroundColor: 'var(--ios-accent)' }}
                      />
                    </span>
                    <span className="text-[12px] font-semibold text-primary-ios tracking-tight">
                      外设电量
                    </span>
                    <span className="text-[10.5px] font-semibold tabular-nums text-secondary-ios">
                      {devices.length}
                    </span>
                  </div>

                  {settings.demoMode && (
                    <button
                      type="button"
                      onClick={() => handlePatchSettings({ demoMode: false })}
                      title="点击退出演示模式，查看真实外设"
                      className="text-[9.5px] font-semibold px-2 py-0.5 rounded-full inline-flex items-center gap-0.5 cursor-pointer active:scale-95"
                      style={{
                        background: 'var(--ios-accent-soft)',
                        color: 'var(--ios-accent)',
                      }}
                    >
                      <span>演示</span>
                      <X size={10} />
                    </button>
                  )}
                </div>

                <div className="flex items-center gap-1">
                  {/* All Devices Management (Active / Removed / Unsupported) */}
                  <LiquidCapsuleButton
                    onClick={() => setRoute('all-devices')}
                    title="所有设备（列表 / 已移除 / 未支持）"
                    className="relative w-7 h-7"
                  >
                    <Layers size={12.5} strokeWidth={2.1} />
                    {extraDeviceBadge > 0 && (
                      <span
                        className="absolute -top-0.5 -right-0.5 w-2 h-2 rounded-full"
                        style={{ background: 'var(--ios-accent)' }}
                      />
                    )}
                  </LiquidCapsuleButton>

                  <LiquidCapsuleButton
                    onClick={() =>
                      handlePatchSettings({ useRealDeviceImages: !settings.useRealDeviceImages })
                    }
                    active={settings.useRealDeviceImages}
                    title={
                      settings.useRealDeviceImages
                        ? '当前：真实设备图（点击切换为极简图标）'
                        : '当前：极简图标（点击切换为真实设备图）'
                    }
                    className="w-7 h-7"
                  >
                    <ImageIcon size={12.5} strokeWidth={2.1} />
                  </LiquidCapsuleButton>

                  <LiquidCapsuleButton
                    onClick={handleRefresh}
                    title="刷新外设电量"
                    className="w-7 h-7"
                  >
                    {isRefreshing ? (
                      <IosSpinner size={12.5} />
                    ) : (
                      <RefreshCw size={12.5} strokeWidth={2.2} />
                    )}
                  </LiquidCapsuleButton>

                  <LiquidCapsuleButton
                    onClick={() => setRoute('settings')}
                    title="偏好设置"
                    className="w-7 h-7"
                  >
                    <Settings size={13} strokeWidth={2.1} />
                  </LiquidCapsuleButton>
                </div>
              </div>

              {/* Compact Segmented Switcher */}
              <div className="mb-2.5">
                <LiquidSegmentedControl<ViewMode>
                  layoutGroupId="view-mode-seg"
                  size="sm"
                  value={settings.viewMode}
                  onChange={(viewMode) => handlePatchSettings({ viewMode })}
                  options={[
                    { value: 'grid', label: '环形卡片', icon: <LayoutGrid size={11.5} /> },
                    { value: 'list', label: '详细列表', icon: <List size={12.5} /> },
                  ]}
                />
              </div>

              {/* Device List / Grid */}
              <div className="ios-scroll flex-1 pr-0.5">
                {devices.length === 0 ? (
                  <div className="lg-card p-5 mt-3 flex flex-col items-center text-center gap-2">
                    <div
                      className="w-10 h-10 rounded-xl flex items-center justify-center"
                      style={{
                        background: isDark ? 'rgba(255,255,255,0.10)' : 'rgba(15,23,42,0.06)',
                      }}
                    >
                      <Usb size={19} className="text-secondary-ios" />
                    </div>
                    <div className="text-[13px] font-semibold text-primary-ios">
                      未检测到无线外设
                    </div>
                    <div className="text-[11px] text-secondary-ios leading-relaxed">
                      插入 2.4G 接收器或连接蓝牙设备，或前往「所有设备」查看已移除与未支持设备。
                    </div>
                    <button
                      type="button"
                      onClick={() => setRoute('all-devices')}
                      className="mt-1 px-3 py-1 rounded-full text-[11px] font-semibold text-white cursor-pointer"
                      style={{ background: 'var(--ios-accent)' }}
                    >
                      查看所有设备
                    </button>
                  </div>
                ) : settings.viewMode === 'grid' ? (
                  <motion.div layout className="grid grid-cols-2 gap-2">
                    <AnimatePresence mode="popLayout">
                      {devices.map((device, index) => (
                        <DeviceGridCard
                          key={device.id}
                          index={index}
                          device={device}
                          lowThreshold={settings.lowBatteryThreshold}
                          useRealImages={settings.useRealDeviceImages}
                          isDark={isDark}
                          paused={!isVisible}
                          onSelect={handleSelectDevice}
                        />
                      ))}
                    </AnimatePresence>
                  </motion.div>
                ) : (
                  <motion.div layout className="flex flex-col gap-2">
                    <AnimatePresence mode="popLayout">
                      {devices.map((device, index) => (
                        <DeviceListRow
                          key={device.id}
                          index={index}
                          device={device}
                          lowThreshold={settings.lowBatteryThreshold}
                          useRealImages={settings.useRealDeviceImages}
                          isDark={isDark}
                          paused={!isVisible}
                          onSelect={handleSelectDevice}
                        />
                      ))}
                    </AnimatePresence>
                  </motion.div>
                )}
              </div>

              {/* Compact Footer */}
              <div className="pt-2 mt-0.5 flex items-center justify-between text-[10px] text-tertiary-ios px-0.5">
                <span className="inline-flex items-center gap-1">
                  {isRefreshing ? (
                    <>
                      <IosSpinner size={10} />
                      <span>正在同步外设…</span>
                    </>
                  ) : (
                    <span>同步于 {formattedTime}</span>
                  )}
                </span>
                <button
                  type="button"
                  onClick={() => setRoute('all-devices')}
                  className="cursor-pointer hover:text-primary-ios transition-colors"
                >
                  所有设备 ({devices.length + hiddenDevices.length + unsupportedDevices.length})
                </button>
              </div>
            </motion.div>

            {/* iOS depth-of-field veil */}
            <AnimatePresence>
              {route !== 'home' && (
                <motion.div
                  key="depth-veil"
                  className="lg-depth-veil"
                  initial={{ opacity: 0 }}
                  animate={{ opacity: 1 }}
                  exit={{ opacity: 0 }}
                  transition={{ duration: 0.2, ease: 'easeOut' }}
                />
              )}
            </AnimatePresence>

            {/* SUB-SHEETS */}
            <AnimatePresence>
              {route === 'detail' && selectedDevice && (
                <DeviceDetailSheet
                  device={selectedDevice}
                  history={historyMap[selectedDevice.id] ?? null}
                  lowThreshold={settings.lowBatteryThreshold}
                  useRealImages={settings.useRealDeviceImages}
                  isDark={isDark}
                  isRefreshing={isRefreshing}
                  onBack={() => setRoute('home')}
                  onRefresh={handleRefresh}
                  onRequestHistory={handleRequestHistory}
                  onSaveMeta={handleSaveDeviceMeta}
                  onHideDevice={handleHideDevice}
                />
              )}

              {route === 'all-devices' && (
                <AllDevicesSheet
                  devices={devices}
                  hiddenDevices={hiddenDevices}
                  unsupportedDevices={unsupportedDevices}
                  useRealImages={settings.useRealDeviceImages}
                  isDark={isDark}
                  isRefreshing={isRefreshing}
                  onBack={() => setRoute('home')}
                  onRefresh={handleRefresh}
                  onSelectDevice={handleSelectDevice}
                  onHideDevice={handleHideDevice}
                  onRestoreDevice={handleRestoreDevice}
                  onPurgeDevice={handlePurgeDevice}
                />
              )}

              {route === 'settings' && (
                <SettingsSheet
                  settings={settings}
                  isDark={isDark}
                  hiddenCount={hiddenDevices.length}
                  unsupportedCount={unsupportedDevices.length}
                  onBack={() => setRoute('home')}
                  onPatchSettings={handlePatchSettings}
                  onTestSound={handleTestSound}
                  onOpenAllDevices={() => setRoute('all-devices')}
                  onOpenInspector={() => setRoute('inspector')}
                  onQuit={handleQuit}
                />
              )}

              {route === 'inspector' && (
                <HidInspectorSheet
                  entries={hidEntries}
                  loading={hidLoading}
                  isDark={isDark}
                  onBack={() => setRoute('settings')}
                  onRescan={handleInspectHid}
                />
              )}
            </AnimatePresence>
          </div>
        </LayoutGroup>
      </motion.div>
    </div>
  );
}

export default App;
