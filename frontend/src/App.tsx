import React, { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { AnimatePresence, LayoutGroup, motion } from 'framer-motion';
import { usePointerSpecular } from './hooks/usePointerSpecular';
import { Image as ImageIcon, LayoutGrid, List, RefreshCw, Settings, Usb, X } from 'lucide-react';
import {
  AppSettings,
  DEFAULT_SETTINGS,
  DeviceBatteryInfo,
  DeviceKind,
  HidDeviceSnapshot,
  ViewMode,
} from './types/device';
import {
  createBrowserPreviewSnapshot,
  isWebViewHost,
  postToHost,
  subscribeHostMessages,
} from './bridge/nativeBridge';
import { DeviceGridCard } from './components/DeviceGridCard';
import { DeviceListRow } from './components/DeviceListRow';
import { DeviceDetailSheet } from './components/DeviceDetailSheet';
import { SettingsSheet } from './components/SettingsSheet';
import { HidInspectorSheet } from './components/HidInspectorSheet';
import { IosSpinner, LiquidCapsuleButton, LiquidSegmentedControl } from './components/IosControls';
import { LowBatteryBanner } from './components/LowBatteryBanner';

type ActiveRoute = 'home' | 'detail' | 'settings' | 'inspector';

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
      snap.settings = { ...snap.settings, themeMode: 'light', viewMode: 'list', useRealDeviceImages: true };
    } else if (shotPreset === 'dark-icons') {
      snap.systemDarkMode = true;
      snap.settings = { ...snap.settings, themeMode: 'dark', viewMode: 'grid', useRealDeviceImages: false };
    } else if (shotPreset === 'light-detail' || shotPreset === 'dark-settings') {
      snap.systemDarkMode = shotPreset === 'dark-settings';
      snap.settings = { ...snap.settings, themeMode: shotPreset === 'dark-settings' ? 'dark' : 'light' };
    }
    return snap;
  }, [inHost, shotPreset]);

  const [devices, setDevices] = useState<DeviceBatteryInfo[]>(initialPreview?.devices ?? []);
  const [settings, setSettings] = useState<AppSettings>(initialPreview?.settings ?? DEFAULT_SETTINGS);
  const [systemDarkMode, setSystemDarkMode] = useState<boolean>(initialPreview?.systemDarkMode ?? true);
  const [updatedAt, setUpdatedAt] = useState<number>(initialPreview?.updatedAt ?? Date.now());

  const [isVisible, setIsVisible] = useState<boolean>(!inHost);
  const [isRefreshing, setIsRefreshing] = useState<boolean>(false);
  const [route, setRoute] = useState<ActiveRoute>(
    shotPreset === 'light-detail' ? 'detail' : shotPreset === 'dark-settings' ? 'settings' : 'home',
  );
  const [selectedDeviceId, setSelectedDeviceId] = useState<string | null>(
    shotPreset === 'light-detail' ? 'preview:gpw2' : null,
  );
  const [lowBannerDevice, setLowBannerDevice] = useState<DeviceBatteryInfo | null>(null);
  const [hidEntries, setHidEntries] = useState<HidDeviceSnapshot[]>([]);
  const [hidLoading, setHidLoading] = useState<boolean>(false);

  const bannerTimerRef = useRef<number | null>(null);
  const shellSpecular = usePointerSpecular<HTMLDivElement>();

  const isDark =
    settings.themeMode === 'dark' || (settings.themeMode === 'system' && systemDarkMode);

  const selectedDevice = useMemo(
    () => devices.find((d) => d.id === selectedDeviceId) ?? null,
    [devices, selectedDeviceId],
  );

  useEffect(() => {
    if (!inHost) return;

    const unsub = subscribeHostMessages((msg) => {
      switch (msg.type) {
        case 'stateUpdate':
          setDevices(msg.payload.devices ?? []);
          setSettings(msg.payload.settings ?? DEFAULT_SETTINGS);
          setSystemDarkMode(Boolean(msg.payload.systemDarkMode));
          setUpdatedAt(msg.payload.updatedAt ?? Date.now());
          setIsRefreshing(false);
          break;

        case 'popupShow':
          setSystemDarkMode(Boolean(msg.payload.systemDarkMode));
          setIsVisible(true);
          break;

        case 'popupHide':
          setIsVisible(false);
          break;

        case 'lowBatteryAlert':
          setLowBannerDevice(msg.payload);
          if (bannerTimerRef.current) window.clearTimeout(bannerTimerRef.current);
          bannerTimerRef.current = window.setTimeout(() => setLowBannerDevice(null), 5000);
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
      }, 400);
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

  const handleSaveDeviceMeta = useCallback(
    (id: string, name: string, kind: DeviceKind, customImage?: string | null) => {
      setDevices((prev) =>
        prev.map((d) =>
          d.id === id
            ? {
                ...d,
                customName: name || null,
                kind,
                customImage: customImage === undefined ? d.customImage : customImage || null,
              }
            : d,
        ),
      );
      if (inHost) {
        postToHost('renameDevice', { id, name, kind, customImage: customImage ?? '' });
      }
    },
    [inHost],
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
  }`;

  return (
    <div
      id="capture-stage"
      className={`w-full h-full ${
        !inHost
          ? isDark
            ? 'flex items-center justify-center bg-[radial-gradient(ellipse_at_top_right,#1e293b,#0f172a_65%)]'
            : 'flex items-center justify-center bg-[linear-gradient(135deg,#e0f2fe_0%,#f0fdf4_50%,#eef2ff_100%)]'
          : 'bg-transparent'
      }`}
    >
      <AnimatePresence
        onExitComplete={() => {
          if (inHost && !isVisible) {
            setRoute('home');
            postToHost('hideWindowDone');
          }
        }}
      >
        {isVisible && (
          <motion.div
            key="liquid-glass-popup"
            ref={shellSpecular.ref}
            onPointerMove={shellSpecular.onPointerMove}
            onPointerLeave={shellSpecular.onPointerLeave}
            initial={{ opacity: 0, scale: 0.86, y: 20 }}
            animate={{
              opacity: 1,
              scale: 1,
              y: 0,
              transition: { type: 'spring', stiffness: 460, damping: 32, mass: 0.8 },
            }}
            exit={{
              opacity: 0,
              scale: 0.9,
              y: 14,
              transition: { duration: 0.17, ease: [0.32, 0.72, 0, 1] },
            }}
            className={`${shellClass} ${!inHost ? '!w-[316px] !h-[436px]' : ''} flex flex-col`}
          >
            {/* Dynamic pointer-following liquid specular sheen */}
            <div className="lg-pointer-sheen" />

            <LowBatteryBanner device={lowBannerDevice} onDismiss={() => setLowBannerDevice(null)} />

            <LayoutGroup>
            <div className="relative z-10 flex-1 flex flex-col overflow-hidden">
              {/* HOME VIEW — iOS depth recede (GPU transform) */}
              <motion.div
                initial={false}
                animate={{
                  scale: route === 'home' ? 1 : 0.93,
                  opacity: route === 'home' ? 1 : 0.55,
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
                        <span className="animate-ping absolute inline-flex h-full w-full rounded-full bg-emerald-400 opacity-65" />
                        <span className="relative inline-flex rounded-full h-1.5 w-1.5 bg-emerald-400" />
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
                          background: 'rgba(10, 132, 255, 0.20)',
                          color: isDark ? '#64D2FF' : '#007AFF',
                        }}
                      >
                        <span>演示</span>
                        <X size={10} />
                      </button>
                    )}
                  </div>

                  <div className="flex items-center gap-1">
                    {/* One-click toggle between Authentic Product Photos & Minimal SF Icons */}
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
                        插入 2.4G 接收器或连接蓝牙设备后点击右上角刷新。
                      </div>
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
                  <span>{settings.useRealDeviceImages ? '实物视图' : '极简图标'}</span>
                </div>
              </motion.div>

              {/* iOS depth-of-field veil: static blur, only opacity animates (GPU-cheap) */}
              <AnimatePresence>
                {route !== 'home' && (
                  <motion.div
                    key="depth-veil"
                    className="lg-depth-veil"
                    initial={{ opacity: 0 }}
                    animate={{ opacity: 1 }}
                    exit={{ opacity: 0 }}
                    transition={{ duration: 0.22, ease: 'easeOut' }}
                  />
                )}
              </AnimatePresence>

              {/* SUB-SHEETS */}
              <AnimatePresence>
                {route === 'detail' && selectedDevice && (
                  <DeviceDetailSheet
                    device={selectedDevice}
                    lowThreshold={settings.lowBatteryThreshold}
                    useRealImages={settings.useRealDeviceImages}
                    isDark={isDark}
                    isRefreshing={isRefreshing}
                    onBack={() => setRoute('home')}
                    onRefresh={handleRefresh}
                    onSaveMeta={handleSaveDeviceMeta}
                  />
                )}

                {route === 'settings' && (
                  <SettingsSheet
                    settings={settings}
                    isDark={isDark}
                    onBack={() => setRoute('home')}
                    onPatchSettings={handlePatchSettings}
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
        )}
      </AnimatePresence>
    </div>
  );
}

export default App;
