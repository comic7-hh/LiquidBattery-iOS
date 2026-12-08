import React, { useState } from 'react';
import { motion } from 'framer-motion';
import {
  Bluetooth,
  Check,
  ChevronLeft,
  Copy,
  EyeOff,
  Radio,
  RefreshCw,
  RotateCcw,
  Trash2,
  Usb,
} from 'lucide-react';
import { DeviceBatteryInfo, UnsupportedDeviceInfo } from '../types/device';
import { DeviceVisual } from './DeviceIcons';
import { IosSpinner, LiquidCapsuleButton } from './IosControls';

interface AllDevicesSheetProps {
  devices: DeviceBatteryInfo[];
  hiddenDevices: DeviceBatteryInfo[];
  unsupportedDevices: UnsupportedDeviceInfo[];
  useRealImages: boolean;
  isDark: boolean;
  isRefreshing: boolean;
  onBack: () => void;
  onRefresh: () => void;
  onSelectDevice: (device: DeviceBatteryInfo) => void;
  onHideDevice: (id: string) => void;
  onRestoreDevice: (id: string) => void;
  onPurgeDevice: (id: string) => void;
}

const UNSUPPORTED_BADGE: Record<UnsupportedDeviceInfo['category'], { label: string; color: string }> = {
  unknown24g: { label: '2.4G 未适配', color: '#FF9F0A' },
  wired: { label: '纯有线 USB', color: '#8E8E93' },
  bluetooth: { label: '无电量蓝牙', color: '#64D2FF' },
  other: { label: '未知设备', color: '#8E8E93' },
};

export const AllDevicesSheet: React.FC<AllDevicesSheetProps> = ({
  devices,
  hiddenDevices,
  unsupportedDevices,
  useRealImages,
  isDark,
  isRefreshing,
  onBack,
  onRefresh,
  onSelectDevice,
  onHideDevice,
  onRestoreDevice,
  onPurgeDevice,
}) => {
  const [copiedId, setCopiedId] = useState<string | null>(null);
  const dividerColor = isDark ? 'rgba(255,255,255,0.08)' : 'rgba(15,23,42,0.07)';

  const copyHardwareId = (u: UnsupportedDeviceInfo) => {
    const text = u.vendorId && u.productId ? `${u.name} (${u.vendorId}:${u.productId})` : u.name;
    navigator.clipboard?.writeText(text).catch(() => {});
    setCopiedId(u.id);
    setTimeout(() => setCopiedId(null), 1200);
  };

  return (
    <motion.div
      key="all-devices-sheet"
      initial={{ x: '100%', opacity: 0.45 }}
      animate={{ x: 0, opacity: 1 }}
      exit={{ x: '100%', opacity: 0.2 }}
      transition={{ type: 'spring', stiffness: 420, damping: 35, mass: 0.82 }}
      className="lg-sheet-surface flex flex-col px-3.5 pt-3 pb-3"
    >
      {/* Top Bar */}
      <div className="flex items-center justify-between mb-2.5">
        <LiquidCapsuleButton onClick={onBack} className="h-7 pl-1.5 pr-2.5 gap-0.5 text-[12px] font-medium">
          <ChevronLeft size={15} strokeWidth={2.3} />
          <span>返回</span>
        </LiquidCapsuleButton>
        <span className="text-[12.5px] font-semibold text-primary-ios">所有设备</span>
        <LiquidCapsuleButton onClick={onRefresh} title="重新扫描外设" className="h-7 w-7">
          {isRefreshing ? <IosSpinner size={12.5} /> : <RefreshCw size={12.5} strokeWidth={2.2} />}
        </LiquidCapsuleButton>
      </div>

      <div className="ios-scroll flex-1 pr-0.5 space-y-2.5">
        {/* Section 1: Active Devices in List */}
        <div className="lg-card p-2.5 space-y-1.5">
          <div className="flex items-center justify-between px-0.5">
            <span className="text-[10px] font-semibold uppercase tracking-wider text-tertiary-ios">
              列表中的设备
            </span>
            <span className="text-[10px] font-semibold tabular-nums text-secondary-ios">
              {devices.length}
            </span>
          </div>

          {devices.length === 0 ? (
            <div className="py-2 text-center text-[11px] text-tertiary-ios">
              当前主列表为空
            </div>
          ) : (
            <div className="divide-y" style={{ borderColor: dividerColor }}>
              {devices.map((d) => (
                <div
                  key={d.id}
                  className="flex items-center gap-2 py-1.5 first:pt-0.5 last:pb-0.5"
                  style={{ borderColor: dividerColor }}
                >
                  <button
                    type="button"
                    onClick={() => onSelectDevice(d)}
                    className="flex items-center gap-2 flex-1 min-w-0 text-left cursor-pointer group"
                  >
                    <div
                      className="w-7 h-7 rounded-lg flex items-center justify-center shrink-0"
                      style={{ background: isDark ? 'rgba(255,255,255,0.08)' : 'rgba(15,23,42,0.05)' }}
                    >
                      <DeviceVisual
                        kind={d.kind}
                        imageKey={d.imageKey}
                        customImage={d.customImage}
                        useRealImage={useRealImages}
                        size={20}
                      />
                    </div>
                    <div className="min-w-0 flex-1">
                      <div className="text-[11.5px] font-semibold text-primary-ios truncate group-hover:underline">
                        {d.customName || d.name}
                      </div>
                      <div className="text-[9.5px] text-tertiary-ios truncate">
                        {d.batteryPercent !== null ? `${d.batteryPercent}%` : '休眠'}
                        {d.excludeFromTray ? ' · 任务栏隐藏' : ''} · {d.protocol.split(' ')[0]}
                      </div>
                    </div>
                  </button>

                  <button
                    type="button"
                    onClick={() => onHideDevice(d.id)}
                    title="从主列表移除（隐藏）"
                    className="h-6 px-2 rounded-full text-[10px] font-medium inline-flex items-center gap-1 cursor-pointer text-secondary-ios hover:text-primary-ios"
                    style={{ background: isDark ? 'rgba(255,255,255,0.08)' : 'rgba(15,23,42,0.06)' }}
                  >
                    <EyeOff size={10.5} />
                    <span>移除</span>
                  </button>
                </div>
              ))}
            </div>
          )}
        </div>

        {/* Section 2: Removed / Hidden Devices (One-click restore) */}
        <div className="lg-card p-2.5 space-y-1.5">
          <div className="flex items-center justify-between px-0.5">
            <span className="text-[10px] font-semibold uppercase tracking-wider text-tertiary-ios">
              已移除的设备
            </span>
            <span className="text-[10px] font-semibold tabular-nums text-secondary-ios">
              {hiddenDevices.length}
            </span>
          </div>

          {hiddenDevices.length === 0 ? (
            <div className="py-2 text-center text-[10.5px] text-tertiary-ios">
              暂无已移除设备 · 移出的设备会保留在此，可一键恢复
            </div>
          ) : (
            <div className="divide-y" style={{ borderColor: dividerColor }}>
              {hiddenDevices.map((d) => (
                <div
                  key={d.id}
                  className="flex items-center gap-2 py-1.5 first:pt-0.5 last:pb-0.5"
                  style={{ borderColor: dividerColor }}
                >
                  <div
                    className="w-7 h-7 rounded-lg flex items-center justify-center shrink-0 opacity-65"
                    style={{ background: isDark ? 'rgba(255,255,255,0.06)' : 'rgba(15,23,42,0.05)' }}
                  >
                    <DeviceVisual
                      kind={d.kind}
                      imageKey={d.imageKey}
                      customImage={d.customImage}
                      useRealImage={useRealImages}
                      size={20}
                    />
                  </div>
                  <div className="min-w-0 flex-1">
                    <div className="text-[11.5px] font-medium text-secondary-ios truncate">
                      {d.customName || d.name}
                    </div>
                    <div className="text-[9.5px] text-tertiary-ios truncate">
                      {d.isOnline ? '当前在线' : '上次缓存'}
                      {d.batteryPercent !== null ? ` · ${d.batteryPercent}%` : ''}
                    </div>
                  </div>

                  <button
                    type="button"
                    onClick={() => onRestoreDevice(d.id)}
                    className="h-6 px-2.5 rounded-full text-[10px] font-semibold text-white inline-flex items-center gap-1 cursor-pointer active:scale-95"
                    style={{ background: '#30D158' }}
                  >
                    <RotateCcw size={10} />
                    <span>恢复</span>
                  </button>

                  <button
                    type="button"
                    onClick={() => onPurgeDevice(d.id)}
                    title="彻底清除记录与历史"
                    className="h-6 w-6 rounded-full inline-flex items-center justify-center cursor-pointer text-tertiary-ios hover:text-[#FF453A]"
                    style={{ background: isDark ? 'rgba(255,255,255,0.06)' : 'rgba(15,23,42,0.05)' }}
                  >
                    <Trash2 size={10.5} />
                  </button>
                </div>
              ))}
            </div>
          )}
        </div>

        {/* Section 3: Discovered Unsupported Devices */}
        <div className="lg-card p-2.5 space-y-1.5">
          <div className="flex items-center justify-between px-0.5">
            <span className="text-[10px] font-semibold uppercase tracking-wider text-tertiary-ios">
              发现但不受支持的设备
            </span>
            <span className="text-[10px] font-semibold tabular-nums text-secondary-ios">
              {unsupportedDevices.length}
            </span>
          </div>

          {unsupportedDevices.length === 0 ? (
            <div className="py-2 text-center text-[10.5px] text-tertiary-ios">
              当前所有已连接外设均已适配支持
            </div>
          ) : (
            <div className="divide-y" style={{ borderColor: dividerColor }}>
              {unsupportedDevices.map((u) => {
                const badge = UNSUPPORTED_BADGE[u.category] ?? UNSUPPORTED_BADGE.other;
                const Icon =
                  u.category === 'bluetooth'
                    ? Bluetooth
                    : u.category === 'unknown24g'
                      ? Radio
                      : Usb;
                const isCopied = copiedId === u.id;

                return (
                  <div
                    key={u.id}
                    className="py-2 first:pt-0.5 last:pb-0.5 space-y-1"
                    style={{ borderColor: dividerColor }}
                  >
                    <div className="flex items-center justify-between gap-1.5">
                      <div className="flex items-center gap-1.5 min-w-0">
                        <Icon size={12.5} className="shrink-0" style={{ color: badge.color }} />
                        <span className="text-[11.5px] font-semibold text-primary-ios truncate">
                          {u.name}
                        </span>
                      </div>

                      <span
                        className="shrink-0 text-[9px] font-semibold px-1.5 py-0.5 rounded-full"
                        style={{
                          background: `${badge.color}22`,
                          color: badge.color,
                        }}
                      >
                        {badge.label}
                      </span>
                    </div>

                    <div className="text-[10px] text-secondary-ios leading-snug">{u.reason}</div>

                    <div className="flex items-center justify-between text-[9.5px] text-tertiary-ios">
                      <span className="tabular-nums">
                        {u.vendorId && u.productId ? `ID ${u.vendorId}:${u.productId}` : u.manufacturer || 'HID'}
                        {u.usagePage ? ` · ${u.usagePage}` : ''}
                      </span>
                      <button
                        type="button"
                        onClick={() => copyHardwareId(u)}
                        className="inline-flex items-center gap-0.5 cursor-pointer hover:text-primary-ios"
                      >
                        {isCopied ? (
                          <>
                            <Check size={10} className="text-[#30D158]" />
                            <span className="text-[#30D158]">已复制</span>
                          </>
                        ) : (
                          <>
                            <Copy size={9.5} />
                            <span>复制 ID</span>
                          </>
                        )}
                      </button>
                    </div>
                  </div>
                );
              })}
            </div>
          )}
        </div>
      </div>
    </motion.div>
  );
};
