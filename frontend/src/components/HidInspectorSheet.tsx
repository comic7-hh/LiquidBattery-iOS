import React, { useEffect } from 'react';
import { motion } from 'framer-motion';
import { ChevronLeft, RefreshCw } from 'lucide-react';
import { HidDeviceSnapshot } from '../types/device';
import { IosSpinner, LiquidCapsuleButton } from './IosControls';

interface HidInspectorSheetProps {
  entries: HidDeviceSnapshot[];
  loading: boolean;
  isDark: boolean;
  onBack: () => void;
  onRescan: () => void;
}

export const HidInspectorSheet: React.FC<HidInspectorSheetProps> = ({
  entries,
  loading,
  isDark,
  onBack,
  onRescan,
}) => {
  useEffect(() => {
    onRescan();
  }, [onRescan]);

  const sorted = [...entries].sort((a, b) => {
    if (a.matchedProvider && !b.matchedProvider) return -1;
    if (!a.matchedProvider && b.matchedProvider) return 1;
    return a.vendorId.localeCompare(b.vendorId);
  });

  return (
    <motion.div
      key="hid-inspector"
      initial={{ x: '100%', opacity: 0.4 }}
      animate={{ x: 0, opacity: 1 }}
      exit={{ x: '100%', opacity: 0.2 }}
      transition={{ type: 'spring', stiffness: 420, damping: 35, mass: 0.82 }}
      className="lg-sheet-surface z-30 flex flex-col px-3.5 pt-3 pb-3"
    >
      <div className="flex items-center justify-between mb-2.5">
        <LiquidCapsuleButton onClick={onBack} className="h-7 pl-1.5 pr-2.5 gap-0.5 text-[12px] font-medium">
          <ChevronLeft size={15} strokeWidth={2.3} />
          <span>设置</span>
        </LiquidCapsuleButton>
        <span className="text-[12px] font-semibold text-primary-ios">USB HID 硬件诊断</span>
        <LiquidCapsuleButton onClick={onRescan} className="h-7 w-7" title="重新扫描">
          {loading ? <IosSpinner size={12.5} /> : <RefreshCw size={12.5} />}
        </LiquidCapsuleButton>
      </div>

      <div className="ios-scroll flex-1 pr-0.5 space-y-1.5">
        {loading && sorted.length === 0 ? (
          <div className="flex flex-col items-center justify-center py-14 gap-2 text-secondary-ios">
            <IosSpinner size={18} />
            <span className="text-[11px]">正在扫描 USB HID 端点…</span>
          </div>
        ) : sorted.length === 0 ? (
          <div className="lg-card p-4 text-center text-[11.5px] text-secondary-ios">
            运行桌面客户端后可查看真实本机 HID 接收器端点。
          </div>
        ) : (
          sorted.map((item, idx) => (
            <div key={`${item.path}-${idx}`} className="lg-card px-2.5 py-2 space-y-0.5">
              <div className="flex items-center justify-between gap-1.5">
                <span className="text-[11.5px] font-semibold text-primary-ios truncate">
                  {item.product}
                </span>
                {item.matchedProvider && (
                  <span
                    className="shrink-0 text-[9.5px] font-semibold px-1.5 py-0.2 rounded-full"
                    style={{
                      background: 'rgba(48, 209, 88, 0.18)',
                      color: isDark ? '#30D158' : '#248A3D',
                    }}
                  >
                    {item.matchedProvider}
                  </span>
                )}
              </div>
              <div className="flex flex-wrap items-center gap-x-2 text-[10px] tabular-nums text-secondary-ios">
                <span>
                  <strong className="text-primary-ios">{item.vendorId}:{item.productId}</strong>
                </span>
                <span>UP {item.usagePage}</span>
                <span>U {item.usage}</span>
                <span className="ml-auto text-tertiary-ios">
                  In:{item.inputLength} Out:{item.outputLength}
                </span>
              </div>
            </div>
          ))
        )}
      </div>
    </motion.div>
  );
};
