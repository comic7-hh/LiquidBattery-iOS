import React from 'react';
import { AnimatePresence, motion } from 'framer-motion';
import { AlertTriangle, CheckCircle2, X, Zap } from 'lucide-react';
import { BatteryNotificationEvent } from '../types/device';

interface LowBatteryBannerProps {
  event: BatteryNotificationEvent | null;
  onDismiss: () => void;
}

export const LowBatteryBanner: React.FC<LowBatteryBannerProps> = ({ event, onDismiss }) => {
  const isChargeStart = event?.eventKind === 'charge_start';
  const isChargeFull = event?.eventKind === 'charge_full';
  const bg = isChargeStart || isChargeFull
    ? 'rgba(34, 177, 76, 0.95)'
    : 'rgba(235, 48, 38, 0.95)';

  return (
    <AnimatePresence>
      {event && (
        <motion.div
          initial={{ y: -44, opacity: 0, scale: 0.94 }}
          animate={{ y: 0, opacity: 1, scale: 1 }}
          exit={{ y: -38, opacity: 0, scale: 0.94 }}
          transition={{ type: 'spring', stiffness: 560, damping: 36 }}
          className="absolute top-2.5 left-3 right-3 z-40 rounded-full px-3 py-1.5 flex items-center gap-2 shadow-lg"
          style={{
            background: bg,
            border: '1px solid rgba(255, 255, 255, 0.34)',
          }}
        >
          {isChargeStart ? (
            <Zap size={13} className="text-white shrink-0" />
          ) : isChargeFull ? (
            <CheckCircle2 size={13} className="text-white shrink-0" />
          ) : (
            <AlertTriangle size={13} className="text-white shrink-0" />
          )}
          <div className="flex-1 min-w-0 text-white text-[11px] font-semibold truncate">
            {event.title} · {event.message}
          </div>
          <button
            type="button"
            onClick={onDismiss}
            className="text-white/80 hover:text-white cursor-pointer p-0.5"
          >
            <X size={12.5} />
          </button>
        </motion.div>
      )}
    </AnimatePresence>
  );
};
