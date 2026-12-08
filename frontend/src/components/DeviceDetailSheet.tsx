import React, { useEffect, useRef, useState } from 'react';
import { motion } from 'framer-motion';
import {
  Check,
  ChevronLeft,
  EyeOff,
  ImagePlus,
  Palette,
  RefreshCw,
  RotateCcw,
  Trash2,
} from 'lucide-react';
import {
  APPLE_ACCENT_PALETTE,
  DeviceBatteryInfo,
  DeviceHistoryPayload,
  DeviceKind,
} from '../types/device';
import { BatteryRing } from './BatteryRing';
import { AnimatedNumber } from './AnimatedNumber';
import { DeviceSymbolIcon } from './DeviceIcons';
import { IosSpinner, IosSwitch, LiquidCapsuleButton } from './IosControls';
import { BatteryHistoryChart } from './BatteryHistoryChart';

interface DeviceDetailSheetProps {
  device: DeviceBatteryInfo;
  history: DeviceHistoryPayload | null;
  lowThreshold: number;
  useRealImages: boolean;
  isDark: boolean;
  isRefreshing: boolean;
  onBack: () => void;
  onRefresh: () => void;
  onRequestHistory: (id: string) => void;
  onSaveMeta: (payload: {
    id: string;
    name: string;
    kind: DeviceKind;
    customImage?: string | null;
    customColor?: string | null;
    excludeFromTray?: boolean;
  }) => void;
  onHideDevice: (id: string) => void;
}

const KIND_OPTIONS: { kind: DeviceKind; label: string }[] = [
  { kind: 'mouse', label: '鼠标' },
  { kind: 'keyboard', label: '键盘' },
  { kind: 'gamepad', label: '手柄' },
  { kind: 'earbuds', label: '入耳' },
  { kind: 'headset', label: '头戴' },
  { kind: 'speaker', label: '音箱' },
  { kind: 'mic', label: '麦' },
  { kind: 'laptop', label: '电脑' },
];

const CONNECTION_TEXT: Record<string, string> = {
  usb24g: '2.4G 无线',
  usbWired: 'USB 有线',
  bluetooth: '蓝牙连接',
  xinput: 'XInput',
  internal: '本机电池',
};

function resizeImageFileToDataUrl(file: File, maxSize = 160): Promise<string> {
  return new Promise((resolve, reject) => {
    const reader = new FileReader();
    reader.onerror = () => reject(new Error('read error'));
    reader.onload = () => {
      const img = new Image();
      img.onerror = () => reject(new Error('img error'));
      img.onload = () => {
        const canvas = document.createElement('canvas');
        canvas.width = maxSize;
        canvas.height = maxSize;
        const ctx = canvas.getContext('2d');
        if (!ctx) return reject(new Error('canvas'));
        const scale = Math.min((maxSize - 12) / img.width, (maxSize - 12) / img.height);
        const w = img.width * scale;
        const h = img.height * scale;
        ctx.clearRect(0, 0, maxSize, maxSize);
        ctx.drawImage(img, (maxSize - w) / 2, (maxSize - h) / 2, w, h);
        resolve(canvas.toDataURL('image/png'));
      };
      img.src = String(reader.result);
    };
    reader.readAsDataURL(file);
  });
}

export const DeviceDetailSheet: React.FC<DeviceDetailSheetProps> = ({
  device,
  history,
  lowThreshold,
  useRealImages,
  isDark,
  isRefreshing,
  onBack,
  onRefresh,
  onRequestHistory,
  onSaveMeta,
  onHideDevice,
}) => {
  const [nameInput, setNameInput] = useState(device.customName || device.name);
  const [selectedKind, setSelectedKind] = useState<DeviceKind>(device.kind);
  const [customImg, setCustomImg] = useState<string | null | undefined>(device.customImage);
  const [customColor, setCustomColor] = useState<string>(device.customColor || '');
  const [excludeFromTray, setExcludeFromTray] = useState<boolean>(Boolean(device.excludeFromTray));
  const [savedToast, setSavedToast] = useState(false);
  const fileInputRef = useRef<HTMLInputElement | null>(null);

  useEffect(() => {
    setNameInput(device.customName || device.name);
    setSelectedKind(device.kind);
    setCustomImg(device.customImage);
    setCustomColor(device.customColor || '');
    setExcludeFromTray(Boolean(device.excludeFromTray));
    onRequestHistory(device.id);
  }, [
    device.id,
    device.customName,
    device.name,
    device.kind,
    device.customImage,
    device.customColor,
    device.excludeFromTray,
    onRequestHistory,
  ]);

  const commitSave = (overrides?: {
    name?: string;
    kind?: DeviceKind;
    customImage?: string | null;
    customColor?: string;
    excludeFromTray?: boolean;
  }) => {
    const nextName = (overrides?.name ?? nameInput).trim();
    const cleanName = nextName === device.name ? '' : nextName;
    const nextKind = overrides?.kind ?? selectedKind;
    const nextImg = overrides?.customImage !== undefined ? overrides.customImage : customImg;
    const nextCol = overrides?.customColor !== undefined ? overrides.customColor : customColor;
    const nextExcl = overrides?.excludeFromTray !== undefined ? overrides.excludeFromTray : excludeFromTray;

    onSaveMeta({
      id: device.id,
      name: cleanName,
      kind: nextKind,
      customImage: nextImg ?? '',
      customColor: nextCol,
      excludeFromTray: nextExcl,
    });
    setSavedToast(true);
    setTimeout(() => setSavedToast(false), 1100);
  };

  const handlePickImage = async (e: React.ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0];
    if (!file) return;
    try {
      const dataUrl = await resizeImageFileToDataUrl(file, 160);
      setCustomImg(dataUrl);
      commitSave({ customImage: dataUrl });
    } catch {
      // Ignore invalid image
    } finally {
      e.target.value = '';
    }
  };

  return (
    <motion.div
      key="detail-sheet"
      initial={{ x: '100%', opacity: 0.45 }}
      animate={{ x: 0, opacity: 1 }}
      exit={{ x: '100%', opacity: 0.2 }}
      transition={{ type: 'spring', stiffness: 420, damping: 35, mass: 0.82 }}
      className="lg-sheet-surface flex flex-col px-3.5 pt-3 pb-3"
    >
      <div className="flex items-center justify-between mb-2">
        <LiquidCapsuleButton onClick={onBack} className="h-7 pl-1.5 pr-2.5 gap-0.5 text-[12px] font-medium">
          <ChevronLeft size={15} strokeWidth={2.3} />
          <span>返回</span>
        </LiquidCapsuleButton>

        <span className="text-[12.5px] font-semibold text-primary-ios truncate max-w-[140px]">
          设备详情
        </span>

        <LiquidCapsuleButton onClick={onRefresh} title="重新探测" className="h-7 w-7">
          {isRefreshing ? <IosSpinner size={12.5} /> : <RefreshCw size={12.5} strokeWidth={2.2} />}
        </LiquidCapsuleButton>
      </div>

      <div className="ios-scroll flex-1 pr-0.5 space-y-2">
        {/* Shared Layout Hero Morphing Card */}
        <motion.div
          layoutId={`card-${device.id}`}
          transition={{ type: 'spring', stiffness: 420, damping: 34, mass: 0.8 }}
          className="lg-card p-3 flex items-center gap-3"
        >
          <BatteryRing
            percent={device.batteryPercent}
            kind={selectedKind}
            imageKey={device.imageKey}
            customImage={customImg}
            customColor={customColor || null}
            useRealImage={useRealImages}
            isCharging={device.isCharging}
            isSleeping={device.isSleeping}
            lowThreshold={lowThreshold}
            size={68}
            strokeWidth={5.4}
            iconSize={40}
            isDark={isDark}
          />

          <div className="flex-1 min-w-0 text-left">
            <div className="flex items-baseline gap-1.5">
              {device.batteryPercent !== null ? (
                <AnimatedNumber
                  value={device.batteryPercent}
                  suffix="%"
                  className="text-[24px] font-bold tracking-tight text-primary-ios leading-none"
                />
              ) : (
                <span className="text-[15px] font-semibold text-secondary-ios">
                  {device.connection === 'usbWired' ? '有线供电中' : '待唤醒'}
                </span>
              )}
              {device.isCharging && (
                <span className="text-[10.5px] font-semibold text-[#30D158]">充电中</span>
              )}
            </div>
            <div className="mt-1 text-[13px] font-semibold text-primary-ios truncate">
              {device.customName || device.name}
            </div>
            <div className="text-[10px] text-tertiary-ios truncate">
              {device.modelSubtitle || device.protocol}
            </div>
          </div>
        </motion.div>

        {/* Battery History Curve + Endurance Prediction */}
        <BatteryHistoryChart
          history={history}
          accentHex={customColor || null}
          isCharging={device.isCharging}
          isDark={isDark}
        />

        {/* Three Compact Telemetry Pills */}
        <div className="grid grid-cols-3 gap-1.5">
          <div className="lg-card px-2 py-1.5 text-center">
            <div className="text-[9px] text-tertiary-ios">连接方式</div>
            <div className="text-[10.5px] font-semibold text-primary-ios mt-0.5 truncate">
              {CONNECTION_TEXT[device.connection] ?? 'USB'}
            </div>
          </div>

          <div className="lg-card px-2 py-1.5 text-center">
            <div className="text-[9px] text-tertiary-ios">通信协议</div>
            <div className="text-[10px] font-semibold text-primary-ios mt-0.5 truncate" title={device.protocol}>
              {device.protocol.split(' ')[0]}
            </div>
          </div>

          <div className="lg-card px-2 py-1.5 text-center">
            <div className="text-[9px] text-tertiary-ios">
              {device.voltageMv ? '电芯电压' : '硬件 ID'}
            </div>
            <div className="text-[10px] font-semibold tabular-nums text-primary-ios mt-0.5 truncate">
              {device.voltageMv
                ? `${device.voltageMv}mV`
                : device.vendorId && device.productId
                  ? `${device.vendorId}:${device.productId}`
                  : '蓝牙原生'}
            </div>
          </div>
        </div>

        {/* Per-device Color, Name & Icon Customization */}
        <div className="lg-card p-2.5 space-y-2.5">
          <div className="flex items-center justify-between">
            <span className="inline-flex items-center gap-1 text-[10px] font-semibold uppercase tracking-wider text-tertiary-ios">
              <Palette size={11} />
              <span>自定义颜色、名称与图标</span>
            </span>

            <div className="flex items-center gap-1">
              <input
                ref={fileInputRef}
                type="file"
                accept="image/png,image/jpeg,image/webp"
                onChange={handlePickImage}
                className="hidden"
              />
              <button
                type="button"
                onClick={() => fileInputRef.current?.click()}
                className="text-[10px] font-medium px-2 py-0.5 rounded-full cursor-pointer inline-flex items-center gap-1"
                style={{
                  background: 'var(--ios-accent-soft)',
                  color: 'var(--ios-accent)',
                }}
              >
                <ImagePlus size={10.5} />
                <span>自定义图</span>
              </button>

              {customImg && (
                <button
                  type="button"
                  onClick={() => {
                    setCustomImg(null);
                    commitSave({ customImage: '' });
                  }}
                  title="恢复默认图"
                  className="text-[10px] px-1 py-0.5 rounded-full cursor-pointer text-secondary-ios hover:text-primary-ios"
                >
                  <RotateCcw size={11} />
                </button>
              )}
            </div>
          </div>

          {/* Device Custom Ring Color Swatches */}
          <div className="flex items-center justify-between gap-1 px-0.5">
            <button
              type="button"
              title="自动随电量变色（绿/黄/红）"
              onClick={() => {
                setCustomColor('');
                commitSave({ customColor: '' });
              }}
              className="w-6 h-6 rounded-full cursor-pointer flex items-center justify-center transition-transform active:scale-90"
              style={{
                background: 'conic-gradient(#30D158, #FFD60A, #FF453A, #0A84FF, #30D158)',
                boxShadow: !customColor
                  ? `0 0 0 2px ${isDark ? '#1c1f29' : '#ffffff'}, 0 0 0 3.5px var(--ios-accent)`
                  : undefined,
              }}
            >
              {!customColor && <Check size={11} strokeWidth={3} className="text-white drop-shadow" />}
            </button>

            {APPLE_ACCENT_PALETTE.map((swatch) => {
              const active = customColor.toLowerCase() === swatch.hex.toLowerCase();
              return (
                <button
                  key={swatch.hex}
                  type="button"
                  title={`设备配色：${swatch.label}`}
                  onClick={() => {
                    setCustomColor(swatch.hex);
                    commitSave({ customColor: swatch.hex });
                  }}
                  className="w-6 h-6 rounded-full cursor-pointer flex items-center justify-center transition-transform active:scale-90"
                  style={{
                    background: swatch.hex,
                    boxShadow: active
                      ? `0 0 0 2px ${isDark ? '#1c1f29' : '#ffffff'}, 0 0 0 3.5px ${swatch.hex}`
                      : undefined,
                  }}
                >
                  {active && <Check size={11} strokeWidth={3} className="text-white" />}
                </button>
              );
            })}
          </div>

          {/* Name input */}
          <div className="flex items-center gap-1.5">
            <input
              type="text"
              value={nameInput}
              onChange={(e) => setNameInput(e.target.value)}
              onKeyDown={(e) => e.key === 'Enter' && commitSave()}
              placeholder={device.name}
              maxLength={28}
              className="flex-1 h-7.5 px-2.5 rounded-lg text-[12px] text-primary-ios placeholder:text-tertiary-ios focus:outline-none"
              style={{
                background: isDark ? 'rgba(0,0,0,0.28)' : 'rgba(15,23,42,0.06)',
                border: isDark ? '1px solid rgba(255,255,255,0.12)' : '1px solid rgba(15,23,42,0.08)',
              }}
            />
            <button
              type="button"
              onClick={() => commitSave()}
              className="h-7.5 px-3 rounded-lg text-[11.5px] font-semibold text-white cursor-pointer inline-flex items-center gap-1 active:scale-95 transition-transform"
              style={{ background: savedToast ? '#30D158' : 'var(--ios-accent)' }}
            >
              {savedToast ? <Check size={12.5} strokeWidth={2.6} /> : <span>保存</span>}
            </button>
          </div>

          {/* Expanded 8-Icon Grid */}
          <div className="grid grid-cols-4 gap-1">
            {KIND_OPTIONS.map((opt) => {
              const active = selectedKind === opt.kind;
              return (
                <button
                  key={opt.kind}
                  type="button"
                  onClick={() => {
                    setSelectedKind(opt.kind);
                    commitSave({ kind: opt.kind });
                  }}
                  className="py-1.5 rounded-lg flex flex-col items-center gap-0.5 cursor-pointer active:scale-95 transition-all"
                  style={{
                    background: active
                      ? 'var(--ios-accent-soft)'
                      : isDark
                        ? 'rgba(255,255,255,0.05)'
                        : 'rgba(15,23,42,0.04)',
                    color: active ? 'var(--ios-accent)' : undefined,
                  }}
                >
                  <DeviceSymbolIcon kind={opt.kind} size={15} />
                  <span className="text-[9.5px] font-medium">{opt.label}</span>
                </button>
              );
            })}
          </div>
        </div>

        {/* Taskbar & Visibility Controls */}
        <div className="lg-card p-2.5 space-y-2">
          <div className="flex items-center justify-between gap-2">
            <div className="min-w-0">
              <div className="text-[11.5px] font-medium text-primary-ios flex items-center gap-1">
                <EyeOff size={12} className="text-secondary-ios" />
                <span>从任务栏图标隐藏</span>
              </div>
              <div className="text-[9.5px] text-tertiary-ios">
                不参与右下角托盘电量环汇总与低电红标
              </div>
            </div>
            <IosSwitch
              checked={excludeFromTray}
              onChange={(next) => {
                setExcludeFromTray(next);
                commitSave({ excludeFromTray: next });
              }}
            />
          </div>

          <button
            type="button"
            onClick={() => {
              onHideDevice(device.id);
              onBack();
            }}
            className="w-full py-1.5 rounded-xl flex items-center justify-center gap-1.5 text-[11.5px] font-semibold cursor-pointer active:scale-[0.98] transition-transform"
            style={{
              background: isDark ? 'rgba(255, 69, 58, 0.14)' : 'rgba(215, 0, 21, 0.08)',
              color: isDark ? '#FF6961' : '#D70015',
            }}
          >
            <Trash2 size={12} />
            <span>从主列表移除（可在所有设备页恢复）</span>
          </button>
        </div>
      </div>
    </motion.div>
  );
};
