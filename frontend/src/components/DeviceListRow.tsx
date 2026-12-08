import React from 'react';
import { motion } from 'framer-motion';
import { ChevronRight, EyeOff } from 'lucide-react';
import { DeviceBatteryInfo, formatMinutesCompact } from '../types/device';
import { BatteryRing, getBatteryAccent } from './BatteryRing';
import { AnimatedNumber } from './AnimatedNumber';
import { usePointerSpecular } from '../hooks/usePointerSpecular';

interface DeviceListRowProps {
  device: DeviceBatteryInfo;
  index: number;
  lowThreshold: number;
  useRealImages: boolean;
  isDark: boolean;
  paused?: boolean;
  onSelect: (device: DeviceBatteryInfo) => void;
}

const CONNECTION_LABEL: Record<string, string> = {
  usb24g: '2.4G',
  usbWired: '有线',
  bluetooth: '蓝牙',
  xinput: 'XInput',
  internal: '本机',
};

export const DeviceListRow: React.FC<DeviceListRowProps> = ({
  device,
  index,
  lowThreshold,
  useRealImages,
  isDark,
  paused = false,
  onSelect,
}) => {
  const { ref, onPointerMove, onPointerLeave } = usePointerSpecular<HTMLButtonElement>();
  const displayName = device.customName || device.name;
  const accent = getBatteryAccent(
    device.batteryPercent,
    device.isCharging,
    lowThreshold,
    isDark,
    device.customColor,
  );
  const remainText = !device.isCharging ? formatMinutesCompact(device.estimatedRemainingMinutes) : null;

  const isShot = typeof window !== 'undefined' && window.location.search.includes('shot=');

  return (
    <motion.button
      ref={ref}
      type="button"
      layout
      layoutId={`card-${device.id}`}
      onPointerMove={onPointerMove}
      onPointerLeave={onPointerLeave}
      onClick={() => onSelect(device)}
      initial={isShot ? false : { opacity: 0, x: -8, scale: 0.97 }}
      animate={{ opacity: 1, x: 0, scale: 1 }}
      exit={{ opacity: 0, x: 10 }}
      transition={{
        type: 'spring',
        stiffness: 430,
        damping: 31,
        mass: 0.76,
        delay: Math.min(index * 0.032, 0.14),
      }}
      whileTap={{ scale: 0.972 }}
      className="lg-card group relative flex items-center gap-2.5 px-2.5 py-2 text-left cursor-pointer focus:outline-none w-full"
    >
      <div className="lg-pointer-sheen" />

      <div className="relative z-10">
        <BatteryRing
          percent={device.batteryPercent}
          kind={device.kind}
          imageKey={device.imageKey}
          customImage={device.customImage}
          customColor={device.customColor}
          useRealImage={useRealImages}
          isCharging={device.isCharging}
          isSleeping={device.isSleeping}
          lowThreshold={lowThreshold}
          size={40}
          strokeWidth={3.8}
          iconSize={24}
          isDark={isDark}
          paused={paused}
        />
      </div>

      <div className="relative z-10 flex-1 min-w-0">
        <div className="flex items-center gap-1.5">
          <span className="truncate text-[12.5px] font-semibold text-primary-ios">
            {displayName}
          </span>
          <span
            className="shrink-0 text-[9.5px] font-medium px-1.5 py-0.2 rounded-full"
            style={{
              background: isDark ? 'rgba(255,255,255,0.10)' : 'rgba(15,23,42,0.065)',
              color: isDark ? 'rgba(255,255,255,0.72)' : 'rgba(15,23,42,0.62)',
            }}
          >
            {CONNECTION_LABEL[device.connection] ?? 'USB'}
          </span>
          {device.excludeFromTray && (
            <span title="已从任务栏图标隐藏" className="text-tertiary-ios shrink-0">
              <EyeOff size={10} />
            </span>
          )}
        </div>

        <div className="mt-1.5 flex items-center gap-2">
          <div
            className="flex-1 h-1.5 rounded-full overflow-hidden"
            style={{ background: isDark ? 'rgba(255,255,255,0.13)' : 'rgba(15,23,42,0.09)' }}
          >
            <motion.div
              className="h-full rounded-full"
              style={{
                background: `linear-gradient(90deg, ${accent.start}, ${accent.end})`,
              }}
              initial={{ width: 0 }}
              animate={{ width: `${device.batteryPercent ?? (device.isCharging ? 100 : 0)}%` }}
              transition={{ type: 'spring', stiffness: 185, damping: 24 }}
            />
          </div>
          <span className="text-[10px] text-tertiary-ios truncate max-w-[82px]">
            {device.isCharging
              ? '充电中'
              : device.isSleeping
                ? '休眠中'
                : remainText
                  ? `约剩 ${remainText}`
                  : device.voltageMv
                    ? `${device.voltageMv}mV`
                    : device.protocol.split(' ')[0]}
          </span>
        </div>
      </div>

      <div className="relative z-10 flex items-center gap-0.5 shrink-0 pl-0.5">
        {device.batteryPercent !== null ? (
          <AnimatedNumber
            value={device.batteryPercent}
            suffix="%"
            className="text-[15.5px] font-semibold text-primary-ios"
          />
        ) : (
          <span className="text-[11px] font-medium text-secondary-ios">
            {device.connection === 'usbWired' ? '供电' : '休眠'}
          </span>
        )}
        <ChevronRight
          size={14}
          className="text-tertiary-ios transition-transform duration-150 group-hover:translate-x-0.5"
        />
      </div>
    </motion.button>
  );
};
