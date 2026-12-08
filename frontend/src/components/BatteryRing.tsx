import React, { useId } from 'react';
import { motion } from 'framer-motion';
import { DeviceKind } from '../types/device';
import { BoltIcon, DeviceVisual, SleepMoonIcon } from './DeviceIcons';

interface BatteryRingProps {
  percent: number | null;
  kind: DeviceKind;
  imageKey?: string | null;
  customImage?: string | null;
  customColor?: string | null;
  useRealImage?: boolean;
  isCharging: boolean;
  isSleeping: boolean;
  lowThreshold: number;
  size?: number;
  strokeWidth?: number;
  iconSize?: number;
  isDark?: boolean;
  paused?: boolean;
}

export function getBatteryAccent(
  percent: number | null,
  isCharging: boolean,
  lowThreshold: number,
  isDark: boolean,
  customColor?: string | null,
): { start: string; end: string; glow: string; solid: string } {
  if (customColor && customColor.trim().startsWith('#')) {
    const hex = customColor.trim();
    return {
      start: hex,
      end: hex,
      glow: `${hex}66`,
      solid: hex,
    };
  }
  if (percent === null) {
    return isDark
      ? { start: '#64D2FF', end: '#0A84FF', glow: 'rgba(10, 132, 255, 0.36)', solid: '#0A84FF' }
      : { start: '#32ADE6', end: '#007AFF', glow: 'rgba(0, 122, 255, 0.28)', solid: '#007AFF' };
  }
  if (isCharging) {
    return isDark
      ? { start: '#30D158', end: '#63E686', glow: 'rgba(48, 209, 88, 0.44)', solid: '#30D158' }
      : { start: '#28CD41', end: '#34C759', glow: 'rgba(40, 205, 65, 0.32)', solid: '#28CD41' };
  }
  if (percent <= lowThreshold) {
    return isDark
      ? { start: '#FF453A', end: '#FF6961', glow: 'rgba(255, 69, 58, 0.46)', solid: '#FF453A' }
      : { start: '#FF3B30', end: '#FF6259', glow: 'rgba(255, 59, 48, 0.32)', solid: '#FF3B30' };
  }
  if (percent <= lowThreshold + 15) {
    return isDark
      ? { start: '#FFD60A', end: '#FFE047', glow: 'rgba(255, 214, 10, 0.38)', solid: '#FFD60A' }
      : { start: '#FF9500', end: '#FFCC00', glow: 'rgba(255, 149, 0, 0.28)', solid: '#FF9500' };
  }
  return isDark
    ? { start: '#30D158', end: '#52DF78', glow: 'rgba(48, 209, 88, 0.36)', solid: '#30D158' }
    : { start: '#28CD41', end: '#34C759', glow: 'rgba(52, 199, 89, 0.28)', solid: '#28CD41' };
}

export const BatteryRing: React.FC<BatteryRingProps> = ({
  percent,
  kind,
  imageKey,
  customImage,
  customColor,
  useRealImage = true,
  isCharging,
  isSleeping,
  lowThreshold,
  size = 54,
  strokeWidth = 4.6,
  iconSize = 31,
  isDark = true,
  paused = false,
}) => {
  const gradId = useId();
  const radius = (size - strokeWidth) / 2;
  const circumference = 2 * Math.PI * radius;
  const clamped = percent === null ? 0 : Math.max(0, Math.min(100, percent));
  const effectiveRatio = percent === null ? 0.25 : Math.max(clamped / 100, 0.03);
  const dashOffset = circumference * (1 - effectiveRatio);
  const accent = getBatteryAccent(percent, isCharging, lowThreshold, isDark, customColor);
  const isLow = percent !== null && !isCharging && percent <= lowThreshold;

  const isShot = typeof window !== 'undefined' && window.location.search.includes('shot=');
  const trackColor = isDark ? 'rgba(255, 255, 255, 0.14)' : 'rgba(15, 23, 42, 0.10)';

  return (
    <div
      className="relative inline-flex items-center justify-center shrink-0"
      style={{ width: size, height: size }}
    >
      {/* Pure GPU radial-gradient breathing halo (auto-paused when popup hidden) */}
      {(isCharging || isLow) && !paused && (
        <motion.div
          className="absolute -inset-2 rounded-full pointer-events-none"
          style={{
            background: `radial-gradient(circle, ${accent.glow} 0%, transparent 70%)`,
          }}
          animate={{ opacity: [0.4, 0.85, 0.4], scale: [0.92, 1.06, 0.92] }}
          transition={{ duration: isLow ? 1.8 : 2.4, repeat: Infinity, ease: 'easeInOut' }}
        />
      )}

      <svg
        width={size}
        height={size}
        viewBox={`0 0 ${size} ${size}`}
        className="-rotate-90 overflow-visible"
      >
        <defs>
          <linearGradient id={gradId} x1="0%" y1="0%" x2="100%" y2="100%">
            <stop offset="0%" stopColor={accent.start} />
            <stop offset="100%" stopColor={accent.end} />
          </linearGradient>
        </defs>

        <circle
          cx={size / 2}
          cy={size / 2}
          r={radius}
          fill="none"
          stroke={trackColor}
          strokeWidth={strokeWidth}
          strokeDasharray={percent === null ? '3.5 3.5' : undefined}
        />

        {percent !== null && (
          <motion.circle
            cx={size / 2}
            cy={size / 2}
            r={radius}
            fill="none"
            stroke={`url(#${gradId})`}
            strokeWidth={strokeWidth}
            strokeLinecap="round"
            strokeDasharray={circumference}
            initial={isShot ? false : { strokeDashoffset: circumference }}
            animate={{ strokeDashoffset: dashOffset }}
            transition={{
              type: 'spring',
              stiffness: 165,
              damping: 23,
              mass: 0.82,
            }}
          />
        )}
      </svg>

      <div
        className="absolute inset-0 flex items-center justify-center text-primary-ios"
        style={{ opacity: isSleeping ? 0.68 : 1 }}
      >
        <DeviceVisual
          kind={kind}
          imageKey={imageKey}
          customImage={customImage}
          useRealImage={useRealImage}
          size={iconSize}
        />
      </div>

      {isCharging && (
        <motion.div
          initial={{ scale: 0.35, opacity: 0 }}
          animate={{ scale: 1, opacity: 1 }}
          transition={{ type: 'spring', stiffness: 480, damping: 24 }}
          className="absolute -top-0.5 -right-0.5 flex items-center justify-center rounded-full"
          style={{
            width: Math.max(15, Math.round(size * 0.27)),
            height: Math.max(15, Math.round(size * 0.27)),
            background: '#30D158',
            color: '#fff',
            boxShadow: '0 2px 6px rgba(48, 209, 88, 0.45)',
          }}
        >
          <BoltIcon size={Math.max(9, Math.round(size * 0.16))} className="ios-pulse-soft" />
        </motion.div>
      )}

      {!isCharging && isSleeping && (
        <motion.div
          initial={{ scale: 0.35, opacity: 0 }}
          animate={{ scale: 1, opacity: 1 }}
          transition={{ type: 'spring', stiffness: 440, damping: 26 }}
          className="absolute -top-0.5 -right-0.5 flex items-center justify-center rounded-full"
          style={{
            width: Math.max(15, Math.round(size * 0.26)),
            height: Math.max(15, Math.round(size * 0.26)),
            background: isDark ? '#5E5CE6' : '#5856D6',
            color: '#fff',
          }}
        >
          <SleepMoonIcon size={Math.max(8, Math.round(size * 0.14))} />
        </motion.div>
      )}
    </div>
  );
};
