import React from 'react';
import { DeviceKind } from '../types/device';

interface IconProps {
  kind: DeviceKind;
  size?: number;
  className?: string;
}

/**
 * Hand-crafted Apple SF Symbols-inspired geometric vector silhouettes for peripherals.
 */
export const DeviceSymbolIcon: React.FC<IconProps> = ({ kind, size = 24, className = '' }) => {
  switch (kind) {
    case 'mouse':
      return (
        <svg width={size} height={size} viewBox="0 0 28 28" fill="none" className={className}>
          <rect
            x="7.2"
            y="3.5"
            width="13.6"
            height="21"
            rx="6.8"
            stroke="currentColor"
            strokeWidth="2"
          />
          <line x1="14" y1="3.8" x2="14" y2="11.2" stroke="currentColor" strokeWidth="1.6" strokeLinecap="round" opacity="0.55" />
          <rect x="12.7" y="6.8" width="2.6" height="4.8" rx="1.3" fill="currentColor" />
        </svg>
      );

    case 'keyboard':
      return (
        <svg width={size} height={size} viewBox="0 0 28 28" fill="none" className={className}>
          <rect
            x="2.8"
            y="6.8"
            width="22.4"
            height="14.4"
            rx="3.8"
            stroke="currentColor"
            strokeWidth="1.95"
          />
          <rect x="6" y="10.2" width="2.4" height="2.2" rx="0.7" fill="currentColor" />
          <rect x="9.6" y="10.2" width="2.4" height="2.2" rx="0.7" fill="currentColor" />
          <rect x="13.2" y="10.2" width="2.4" height="2.2" rx="0.7" fill="currentColor" />
          <rect x="16.8" y="10.2" width="2.4" height="2.2" rx="0.7" fill="currentColor" />
          <rect x="20.2" y="10.2" width="1.8" height="2.2" rx="0.7" fill="currentColor" />
          <rect x="6" y="13.5" width="3" height="2.1" rx="0.7" fill="currentColor" opacity="0.88" />
          <rect x="10.2" y="13.5" width="2.4" height="2.1" rx="0.7" fill="currentColor" opacity="0.88" />
          <rect x="13.8" y="13.5" width="2.4" height="2.1" rx="0.7" fill="currentColor" opacity="0.88" />
          <rect x="17.4" y="13.5" width="4.6" height="2.1" rx="0.7" fill="currentColor" opacity="0.88" />
          <rect x="9.2" y="16.8" width="9.6" height="2" rx="1" fill="currentColor" />
        </svg>
      );

    case 'gamepad':
      return (
        <svg width={size} height={size} viewBox="0 0 28 28" fill="none" className={className}>
          <path
            d="M7.6 8.2H20.4C22.9 8.2 24.8 10.1 25.1 12.6L25.6 17.1C25.9 19.6 23.9 21.6 21.5 21.2C20.2 21.0 19.1 20.1 18.4 19.0L17.4 17.5H10.6L9.6 19.0C8.9 20.1 7.8 21.0 6.5 21.2C4.1 21.6 2.1 19.6 2.4 17.1L2.9 12.6C3.2 10.1 5.1 8.2 7.6 8.2Z"
            stroke="currentColor"
            strokeWidth="1.95"
            strokeLinejoin="round"
          />
          <path d="M8.8 11.2V14.8M7 13H10.6" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" />
          <circle cx="19.8" cy="11.8" r="1.1" fill="currentColor" />
          <circle cx="17.8" cy="13.7" r="1.1" fill="currentColor" />
          <circle cx="21.5" cy="13.7" r="1.1" fill="currentColor" />
          <circle cx="19.8" cy="15.4" r="1.1" fill="currentColor" />
        </svg>
      );

    case 'headset':
      return (
        <svg width={size} height={size} viewBox="0 0 28 28" fill="none" className={className}>
          <path
            d="M5.5 15.2V13.8C5.5 9.1 9.3 5.3 14 5.3C18.7 5.3 22.5 9.1 22.5 13.8V15.2"
            stroke="currentColor"
            strokeWidth="2.1"
            strokeLinecap="round"
          />
          <rect x="4" y="14.5" width="4.5" height="7.8" rx="2.2" fill="currentColor" />
          <rect x="19.5" y="14.5" width="4.5" height="7.8" rx="2.2" fill="currentColor" />
        </svg>
      );

    case 'earbuds':
      return (
        <svg width={size} height={size} viewBox="0 0 28 28" fill="none" className={className}>
          <path
            d="M8.5 7.2C6.5 7.2 5.2 8.7 5.2 10.6C5.2 12.5 6.4 13.8 8 14V20.2C8 21 8.6 21.6 9.4 21.6C10.2 21.6 10.8 21 10.8 20.2V10.6C10.8 8.7 10.2 7.2 8.5 7.2Z"
            stroke="currentColor"
            strokeWidth="1.9"
            strokeLinejoin="round"
          />
          <path
            d="M19.5 7.2C21.5 7.2 22.8 8.7 22.8 10.6C22.8 12.5 21.6 13.8 20 14V20.2C20 21 19.4 21.6 18.6 21.6C17.8 21.6 17.2 21 17.2 20.2V10.6C17.2 8.7 17.8 7.2 19.5 7.2Z"
            stroke="currentColor"
            strokeWidth="1.9"
            strokeLinejoin="round"
          />
          <circle cx="8" cy="10.6" r="1.2" fill="currentColor" />
          <circle cx="20" cy="10.6" r="1.2" fill="currentColor" />
        </svg>
      );

    case 'speaker':
      return (
        <svg width={size} height={size} viewBox="0 0 28 28" fill="none" className={className}>
          <rect x="6.5" y="3.8" width="15" height="20.4" rx="3.4" stroke="currentColor" strokeWidth="1.95" />
          <circle cx="14" cy="9.2" r="2" fill="currentColor" />
          <circle cx="14" cy="17.2" r="4" stroke="currentColor" strokeWidth="1.85" />
          <circle cx="14" cy="17.2" r="1.4" fill="currentColor" />
        </svg>
      );

    case 'mic':
      return (
        <svg width={size} height={size} viewBox="0 0 28 28" fill="none" className={className}>
          <rect x="10.2" y="4.2" width="7.6" height="12" rx="3.8" stroke="currentColor" strokeWidth="1.95" />
          <path d="M6.8 13.5C6.8 17.5 10 20.2 14 20.2C18 20.2 21.2 17.5 21.2 13.5" stroke="currentColor" strokeWidth="1.95" strokeLinecap="round" />
          <path d="M14 20.2V23.8M10.4 23.8H17.6" stroke="currentColor" strokeWidth="1.95" strokeLinecap="round" />
        </svg>
      );

    case 'laptop':
      return (
        <svg width={size} height={size} viewBox="0 0 28 28" fill="none" className={className}>
          <rect x="5" y="6.2" width="18" height="12.4" rx="2.4" stroke="currentColor" strokeWidth="2" />
          <path d="M2.8 21H25.2" stroke="currentColor" strokeWidth="2.2" strokeLinecap="round" />
        </svg>
      );

    default:
      return (
        <svg width={size} height={size} viewBox="0 0 28 28" fill="none" className={className}>
          <rect x="6.5" y="7.5" width="15" height="13" rx="3.2" stroke="currentColor" strokeWidth="2" />
          <circle cx="14" cy="14" r="2.5" fill="currentColor" />
        </svg>
      );
  }
};

export interface DeviceVisualProps {
  kind: DeviceKind;
  imageKey?: string | null;
  customImage?: string | null;
  useRealImage?: boolean;
  size?: number;
  className?: string;
}

const BUILTIN_IMAGE_MAP: Record<string, string> = {
  gpw2: './devices/gpw2.png',
  aula_f87: './devices/aula_f87.png',
  atk_a9: './devices/atk_a9.png',
  vader4: './devices/vader4.png',
  enco_free4: './devices/enco_free4.png',
};

export const DeviceVisual: React.FC<DeviceVisualProps> = ({
  kind,
  imageKey,
  customImage,
  useRealImage = true,
  size = 24,
  className = '',
}) => {
  const imgSrc = useRealImage
    ? customImage || (imageKey ? BUILTIN_IMAGE_MAP[imageKey] : null)
    : null;

  if (imgSrc) {
    return (
      <img
        src={imgSrc}
        alt=""
        draggable={false}
        style={{ width: size, height: size }}
        className={`device-photo select-none ${className}`}
      />
    );
  }

  return <DeviceSymbolIcon kind={kind} size={Math.round(size * 0.78)} className={className} />;
};

export const BoltIcon: React.FC<{ size?: number; className?: string }> = ({ size = 12, className = '' }) => (
  <svg width={size} height={size} viewBox="0 0 16 16" fill="currentColor" className={className}>
    <path d="M9.6 1.2L3.5 8.9C3.2 9.3 3.5 9.9 4 9.9H7.5L6.4 14.8L12.5 7.1C12.8 6.7 12.5 6.1 12 6.1H8.5L9.6 1.2Z" />
  </svg>
);

export const SleepMoonIcon: React.FC<{ size?: number; className?: string }> = ({ size = 11, className = '' }) => (
  <svg width={size} height={size} viewBox="0 0 16 16" fill="currentColor" className={className}>
    <path d="M12.9 10.6A5.6 5.6 0 0 1 6.1 2.9a.4.4 0 0 0-.5-.5A6.2 6.2 0 1 0 13.4 11a.4.4 0 0 0-.5-.4Z" />
  </svg>
);
