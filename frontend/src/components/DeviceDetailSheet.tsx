import React, { useEffect, useRef, useState } from 'react';
import { motion } from 'framer-motion';
import { Check, ChevronLeft, ImagePlus, RefreshCw, RotateCcw } from 'lucide-react';
import { DeviceBatteryInfo, DeviceKind } from '../types/device';
import { BatteryRing } from './BatteryRing';
import { AnimatedNumber } from './AnimatedNumber';
import { DeviceSymbolIcon } from './DeviceIcons';
import { IosSpinner, LiquidCapsuleButton } from './IosControls';

interface DeviceDetailSheetProps {
  device: DeviceBatteryInfo;
  lowThreshold: number;
  useRealImages: boolean;
  isDark: boolean;
  isRefreshing: boolean;
  onBack: () => void;
  onRefresh: () => void;
  onSaveMeta: (id: string, name: string, kind: DeviceKind, customImage?: string | null) => void;
}

const KIND_OPTIONS: { kind: DeviceKind; label: string }[] = [
  { kind: 'mouse', label: '鼠标' },
  { kind: 'keyboard', label: '键盘' },
  { kind: 'gamepad', label: '手柄' },
  { kind: 'headset', label: '耳机' },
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
  lowThreshold,
  useRealImages,
  isDark,
  isRefreshing,
  onBack,
  onRefresh,
  onSaveMeta,
}) => {
  const [nameInput, setNameInput] = useState(device.customName || device.name);
  const [selectedKind, setSelectedKind] = useState<DeviceKind>(device.kind);
  const [customImg, setCustomImg] = useState<string | null | undefined>(device.customImage);
  const [savedToast, setSavedToast] = useState(false);
  const fileInputRef = useRef<HTMLInputElement | null>(null);

  useEffect(() => {
    setNameInput(device.customName || device.name);
    setSelectedKind(device.kind);
    setCustomImg(device.customImage);
  }, [device.id, device.customName, device.name, device.kind, device.customImage]);

  const commitSave = (nextName: string, nextKind: DeviceKind, nextImg: string | null | undefined) => {
    const trimmed = nextName.trim();
    const cleanName = trimmed === device.name ? '' : trimmed;
    onSaveMeta(device.id, cleanName, nextKind, nextImg ?? '');
    setSavedToast(true);
    setTimeout(() => setSavedToast(false), 1200);
  };

  const handlePickImage = async (e: React.ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0];
    if (!file) return;
    try {
      const dataUrl = await resizeImageFileToDataUrl(file, 160);
      setCustomImg(dataUrl);
      commitSave(nameInput, selectedKind, dataUrl);
    } catch {
      // Ignore invalid image
    } finally {
      e.target.value = '';
    }
  };

  return (
    <motion.div
      key="detail-sheet"
      initial={{ x: '100%', opacity: 0.4 }}
      animate={{ x: 0, opacity: 1 }}
      exit={{ x: '100%', opacity: 0.2 }}
      transition={{ type: 'spring', stiffness: 420, damping: 35, mass: 0.82 }}
      className="lg-sheet-surface flex flex-col px-3.5 pt-3 pb-3"
    >
      <div className="flex items-center justify-between mb-2.5">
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
          className="lg-card p-3.5 flex flex-col items-center text-center"
        >
          <BatteryRing
            percent={device.batteryPercent}
            kind={selectedKind}
            imageKey={device.imageKey}
            customImage={customImg}
            useRealImage={useRealImages}
            isCharging={device.isCharging}
            isSleeping={device.isSleeping}
            lowThreshold={lowThreshold}
            size={84}
            strokeWidth={6.2}
            iconSize={50}
            isDark={isDark}
          />

          <div className="mt-2 flex items-baseline gap-1">
            {device.batteryPercent !== null ? (
              <AnimatedNumber
                value={device.batteryPercent}
                suffix="%"
                className="text-[26px] font-bold tracking-tight text-primary-ios leading-none"
              />
            ) : (
              <span className="text-[17px] font-semibold text-secondary-ios">
                {device.connection === 'usbWired' ? '有线供电中' : '待唤醒'}
              </span>
            )}
          </div>

          <div className="mt-1 text-[13.5px] font-semibold text-primary-ios">
            {device.customName || device.name}
          </div>
          {device.modelSubtitle && (
            <div className="text-[10.5px] text-tertiary-ios">{device.modelSubtitle}</div>
          )}
        </motion.div>

        {/* Three Metric Pills */}
        <div className="grid grid-cols-3 gap-1.5">
          <div className="lg-card px-2 py-2 text-center">
            <div className="text-[9.5px] text-tertiary-ios">连接方式</div>
            <div className="text-[11px] font-semibold text-primary-ios mt-0.5 truncate">
              {CONNECTION_TEXT[device.connection] ?? 'USB'}
            </div>
          </div>

          <div className="lg-card px-2 py-2 text-center">
            <div className="text-[9.5px] text-tertiary-ios">通信协议</div>
            <div className="text-[10.5px] font-semibold text-primary-ios mt-0.5 truncate" title={device.protocol}>
              {device.protocol.split(' ')[0]}
            </div>
          </div>

          <div className="lg-card px-2 py-2 text-center">
            <div className="text-[9.5px] text-tertiary-ios">
              {device.voltageMv ? '电芯电压' : '硬件 ID'}
            </div>
            <div className="text-[10.5px] font-semibold tabular-nums text-primary-ios mt-0.5 truncate">
              {device.voltageMv
                ? `${device.voltageMv}mV`
                : device.vendorId && device.productId
                  ? `${device.vendorId}:${device.productId}`
                  : '蓝牙原生'}
            </div>
          </div>
        </div>

        {device.note && (
          <div className="lg-card px-3 py-2 text-[10.5px] leading-relaxed text-secondary-ios">
            {device.note}
          </div>
        )}

        {/* Customization */}
        <div className="lg-card p-2.5 space-y-2">
          <div className="flex items-center justify-between">
            <span className="text-[10px] font-semibold uppercase tracking-wider text-tertiary-ios">
              个性化与设备图
            </span>

            <div className="flex items-center gap-1.5">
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
                className="text-[10.5px] font-medium px-2 py-0.5 rounded-full cursor-pointer inline-flex items-center gap-1"
                style={{
                  background: isDark ? 'rgba(10,132,255,0.20)' : 'rgba(0,122,255,0.12)',
                  color: isDark ? '#64D2FF' : '#007AFF',
                }}
              >
                <ImagePlus size={11} />
                <span>自定义图</span>
              </button>

              {customImg && (
                <button
                  type="button"
                  onClick={() => {
                    setCustomImg(null);
                    commitSave(nameInput, selectedKind, '');
                  }}
                  title="恢复默认图"
                  className="text-[10.5px] px-1.5 py-0.5 rounded-full cursor-pointer text-secondary-ios hover:text-primary-ios"
                >
                  <RotateCcw size={11} />
                </button>
              )}
            </div>
          </div>

          <div className="flex items-center gap-1.5">
            <input
              type="text"
              value={nameInput}
              onChange={(e) => setNameInput(e.target.value)}
              onKeyDown={(e) => e.key === 'Enter' && commitSave(nameInput, selectedKind, customImg)}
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
              onClick={() => commitSave(nameInput, selectedKind, customImg)}
              className="h-7.5 px-3 rounded-lg text-[11.5px] font-semibold text-white cursor-pointer inline-flex items-center gap-1 active:scale-95 transition-transform"
              style={{ background: savedToast ? '#30D158' : '#0A84FF' }}
            >
              {savedToast ? <Check size={12.5} strokeWidth={2.6} /> : <span>保存</span>}
            </button>
          </div>

          <div className="flex items-center justify-between gap-1">
            {KIND_OPTIONS.map((opt) => {
              const active = selectedKind === opt.kind;
              return (
                <button
                  key={opt.kind}
                  type="button"
                  onClick={() => {
                    setSelectedKind(opt.kind);
                    commitSave(nameInput, opt.kind, customImg);
                  }}
                  className="flex-1 py-1.5 rounded-lg flex flex-col items-center gap-0.5 cursor-pointer active:scale-95 transition-all"
                  style={{
                    background: active
                      ? isDark
                        ? 'rgba(10, 132, 255, 0.28)'
                        : 'rgba(0, 122, 255, 0.14)'
                      : isDark
                        ? 'rgba(255,255,255,0.05)'
                        : 'rgba(15,23,42,0.04)',
                    color: active ? (isDark ? '#64D2FF' : '#007AFF') : undefined,
                  }}
                >
                  <DeviceSymbolIcon kind={opt.kind} size={15} />
                  <span className="text-[9.5px] font-medium">{opt.label}</span>
                </button>
              );
            })}
          </div>
        </div>
      </div>
    </motion.div>
  );
};
