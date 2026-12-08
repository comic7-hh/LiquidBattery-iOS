import React from 'react';
import { motion } from 'framer-motion';
import { EyeOff } from 'lucide-react';
import { DeviceBatteryInfo, formatMinutesCompact } from '../types/device';
import { BatteryRing } from './BatteryRing';
import { AnimatedNumber } from './AnimatedNumber';
import { usePointerSpecular } from '../hooks/usePointerSpecular';

interface DeviceGridCardProps {
  device: DeviceBatteryInfo;
  index: number;
  lowThreshold: number;
  useRealImages: boolean;
  isDark: boolean;
  paused?: boolean;
  onSelect: (device: DeviceBatteryInfo) => void;
}

const CONNECTION_BADGE: Record<string, string> = {
  usb24g: '2.4G',
  usbWired: '有线',
  bluetooth: '蓝牙',
  xinput: 'XInput',
  internal: '本机',
};

export const DeviceGridCard: React.FC<DeviceGridCardProps> = ({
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
      initial={isShot ? false : { opacity: 0, y: 10, scale: 0.94 }}
      animate={{ opacity: 1, y: 0, scale: 1 }}
      exit={{ opacity: 0, scale: 0.9 }}
      transition={{
        type: 'spring',
        stiffness: 440,
        damping: 31,
        mass: 0.76,
        delay: Math.min(index * 0.032, 0.14),
      }}
      whileHover={{ y: -1.5 }}
      whileTap={{ scale: 0.955 }}
      className="lg-card group relative flex flex-col items-center text-center p-2.5 cursor-pointer focus:outline-none w-full"
    >
      <div className="lg-pointer-sheen" />

      {/* Top micro connection pill */}
      <div className="relative z-10 w-full flex items-center justify-between mb-1 px-0.5">
        <span className="inline-flex items-center gap-1">
          <span
            className="text-[9.5px] font-semibold tracking-wide px-1.5 py-0.2 rounded-full"
            style={{
              background: isDark ? 'rgba(255,255,255,0.10)' : 'rgba(15,23,42,0.065)',
              color: isDark ? 'rgba(255,255,255,0.72)' : 'rgba(15,23,42,0.62)',
            }}
          >
            {CONNECTION_BADGE[device.connection] ?? 'USB'}
          </span>
          {device.excludeFromTray && (
            <span title="已从任务栏图标隐藏" className="text-tertiary-ios">
              <EyeOff size={9.5} />
            </span>
          )}
        </span>

        {device.isCharging ? (
          <span
            className="text-[9.5px] font-semibold"
            style={{ color: isDark ? '#30D158' : '#248A3D' }}
          >
            充电中
          </span>
        ) : device.isSleeping ? (
          <span className="text-[9.5px] font-medium text-tertiary-ios">休眠</span>
        ) : remainText ? (
          <span className="text-[9.5px] tabular-nums text-tertiary-ios">剩 {remainText}</span>
        ) : device.voltageMv ? (
          <span className="text-[9.5px] tabular-nums text-tertiary-ios">
            {(device.voltageMv / 1000).toFixed(2)}V
          </span>
        ) : (
          <span className="w-1.5 h-1.5 rounded-full bg-emerald-400/85" />
        )}
      </div>

      {/* Ring + Authentic Product Photo */}
      <div className="relative z-10 my-0.5">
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
          size={52}
          strokeWidth={4.5}
          iconSize={31}
          isDark={isDark}
          paused={paused}
        />
      </div>

      {/* Crisp SF Pro percentage */}
      <div className="relative z-10 mt-1 flex items-baseline justify-center">
        {device.batteryPercent !== null ? (
          <AnimatedNumber
            value={device.batteryPercent}
            suffix="%"
            className="text-[17px] font-semibold tracking-tight text-primary-ios leading-none"
          />
        ) : (
          <span className="text-[12.5px] font-medium text-secondary-ios leading-none py-0.5">
            {device.connection === 'usbWired' ? '供电中' : '休眠中'}
          </span>
        )}
      </div>

      {/* Device name */}
      <div className="relative z-10 mt-1 w-full truncate text-[11px] font-medium text-secondary-ios group-hover:text-primary-ios transition-colors">
        {displayName}
      </div>
    </motion.button>
  );
};
