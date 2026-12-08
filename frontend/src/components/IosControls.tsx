import React, { useState } from 'react';
import { motion } from 'framer-motion';

/**
 * 1:1 Apple UIActivityIndicatorView (12 radial petals fading clockwise).
 */
export const IosSpinner: React.FC<{ size?: number; className?: string }> = ({ size = 14, className = '' }) => {
  const blades = Array.from({ length: 12 }, (_, i) => i);
  return (
    <span
      className={`relative inline-block shrink-0 ${className}`}
      style={{ width: size, height: size }}
      aria-label="加载中"
    >
      {blades.map((idx) => (
        <span
          key={idx}
          className="ios-spinner-blade absolute left-1/2 top-0 block rounded-full bg-current"
          style={{
            width: Math.max(1.4, size * 0.115),
            height: size * 0.29,
            marginLeft: -(Math.max(1.4, size * 0.115) / 2),
            transformOrigin: `50% ${size / 2}px`,
            transform: `rotate(${idx * 30}deg)`,
            animationDelay: `${-((12 - idx) * (0.85 / 12)).toFixed(3)}s`,
          }}
        />
      ))}
    </span>
  );
};

/**
 * 1:1 Apple iOS UISwitch with signature horizontal pill stretch on press-and-hold!
 * Follows user-selected global accent color seamlessly.
 */
export const IosSwitch: React.FC<{
  checked: boolean;
  onChange: (next: boolean) => void;
  disabled?: boolean;
}> = ({ checked, onChange, disabled = false }) => {
  const [pressed, setPressed] = useState(false);

  const thumbWidth = pressed ? 26 : 21;
  const trackWidth = 42;
  const padding = 2;
  const xPos = checked ? trackWidth - padding * 2 - thumbWidth : 0;

  return (
    <button
      type="button"
      role="switch"
      aria-checked={checked}
      disabled={disabled}
      onPointerDown={() => !disabled && setPressed(true)}
      onPointerUp={() => setPressed(false)}
      onPointerLeave={() => setPressed(false)}
      onPointerCancel={() => setPressed(false)}
      onClick={() => !disabled && onChange(!checked)}
      className="relative inline-flex items-center rounded-full cursor-pointer transition-colors duration-200 focus:outline-none disabled:opacity-45 shrink-0"
      style={{
        width: trackWidth,
        height: 25,
        padding,
        backgroundColor: checked ? 'var(--ios-accent)' : 'rgba(120, 120, 128, 0.32)',
        boxShadow: checked ? '0 0 10px var(--ios-accent-glow)' : undefined,
      }}
    >
      <motion.span
        className="block rounded-full bg-white"
        animate={{ x: xPos, width: thumbWidth }}
        transition={{ type: 'spring', stiffness: 540, damping: 32, mass: 0.7 }}
        style={{
          height: 21,
          boxShadow: '0 1.5px 5px rgba(0,0,0,0.26)',
        }}
      />
    </button>
  );
};

/**
 * iOS 26 Liquid Glass Segmented Control with spring-gliding refractive pill thumb.
 */
export function LiquidSegmentedControl<T extends string>({
  options,
  value,
  onChange,
  layoutGroupId,
  size = 'md',
}: {
  options: { value: T; label: string; icon?: React.ReactNode }[];
  value: T;
  onChange: (val: T) => void;
  layoutGroupId: string;
  size?: 'sm' | 'md';
}) {
  return (
    <div className="lg-segment-track relative inline-flex items-center w-full">
      {options.map((opt) => {
        const active = opt.value === value;
        return (
          <motion.button
            key={opt.value}
            type="button"
            whileTap={{ scale: 0.96 }}
            onClick={() => onChange(opt.value)}
            className={`relative z-10 flex-1 inline-flex items-center justify-center gap-1 font-medium cursor-pointer transition-colors duration-150 ${
              size === 'sm' ? 'h-6 text-[11px] px-2' : 'h-7 text-[12px] px-2.5'
            } ${active ? 'text-primary-ios' : 'text-secondary-ios hover:text-primary-ios'}`}
          >
            {active && (
              <motion.span
                layoutId={layoutGroupId}
                className="lg-segment-thumb absolute inset-0 -z-10"
                transition={{
                  type: 'spring',
                  stiffness: 470,
                  damping: 33,
                  mass: 0.76,
                }}
              />
            )}
            {opt.icon}
            <span>{opt.label}</span>
          </motion.button>
        );
      })}
    </div>
  );
}

/**
 * Tactile iOS 26 Liquid Glass spring capsule button.
 */
export const LiquidCapsuleButton: React.FC<{
  onClick?: () => void;
  title?: string;
  active?: boolean;
  className?: string;
  children: React.ReactNode;
}> = ({ onClick, title, active = false, className = '', children }) => (
  <motion.button
    type="button"
    title={title}
    onClick={onClick}
    whileHover={{ scale: 1.05 }}
    whileTap={{ scale: 0.9 }}
    transition={{ type: 'spring', stiffness: 520, damping: 28 }}
    style={
      active
        ? {
            background: 'var(--ios-accent-soft)',
            borderColor: 'var(--ios-accent-border)',
            color: 'var(--ios-accent)',
          }
        : undefined
    }
    className={`lg-capsule inline-flex items-center justify-center cursor-pointer text-primary-ios focus:outline-none ${className}`}
  >
    {children}
  </motion.button>
);
