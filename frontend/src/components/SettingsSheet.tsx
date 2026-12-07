import React from 'react';
import { motion } from 'framer-motion';
import { ChevronLeft, ChevronRight, Cpu, Power, Sparkles } from 'lucide-react';
import { AppSettings, GlassStyle, ThemeMode } from '../types/device';
import { IosSwitch, LiquidCapsuleButton, LiquidSegmentedControl } from './IosControls';

interface SettingsSheetProps {
  settings: AppSettings;
  isDark: boolean;
  onBack: () => void;
  onPatchSettings: (patch: Partial<AppSettings>) => void;
  onOpenInspector: () => void;
  onQuit: () => void;
}

const REFRESH_OPTIONS = [
  { value: '10', label: '10秒' },
  { value: '30', label: '30秒' },
  { value: '60', label: '1分钟' },
  { value: '120', label: '2分钟' },
];

export const SettingsSheet: React.FC<SettingsSheetProps> = ({
  settings,
  isDark,
  onBack,
  onPatchSettings,
  onOpenInspector,
  onQuit,
}) => {
  const dividerColor = isDark ? 'rgba(255,255,255,0.08)' : 'rgba(15,23,42,0.07)';

  return (
    <motion.div
      key="settings-sheet"
      initial={{ x: '100%', opacity: 0.4 }}
      animate={{ x: 0, opacity: 1 }}
      exit={{ x: '100%', opacity: 0.2 }}
      transition={{ type: 'spring', stiffness: 420, damping: 35, mass: 0.82 }}
      className="lg-sheet-surface flex flex-col px-3.5 pt-3 pb-3"
    >
      <div className="flex items-center justify-between mb-2.5">
        <LiquidCapsuleButton onClick={onBack} className="h-7 pl-1.5 pr-2.5 gap-0.5 text-[12px] font-medium">
          <ChevronLeft size={15} strokeWidth={2.3} />
          <span>完成</span>
        </LiquidCapsuleButton>
        <span className="text-[12.5px] font-semibold text-primary-ios">设置</span>
        <div className="w-12" />
      </div>

      <div className="ios-scroll flex-1 pr-0.5 space-y-2.5">
        {/* Appearance */}
        <div className="lg-card p-3 space-y-2.5">
          <div className="flex items-center gap-1 text-[10px] font-semibold uppercase tracking-wider text-tertiary-ios">
            <Sparkles size={11} />
            <span>外观与设备显示</span>
          </div>

          <LiquidSegmentedControl<ThemeMode>
            layoutGroupId="theme-seg"
            size="sm"
            value={settings.themeMode}
            onChange={(themeMode) => onPatchSettings({ themeMode })}
            options={[
              { value: 'system', label: '跟随系统' },
              { value: 'dark', label: '深色' },
              { value: 'light', label: '浅色' },
            ]}
          />

          <LiquidSegmentedControl<GlassStyle>
            layoutGroupId="glass-seg"
            size="sm"
            value={settings.glassStyle}
            onChange={(glassStyle) => onPatchSettings({ glassStyle })}
            options={[
              { value: 'liquid-glass', label: 'iOS 26 液态玻璃' },
              { value: 'classic-frost', label: '经典磨砂' },
            ]}
          />

          <div className="flex items-center justify-between pt-2" style={{ borderTop: `1px solid ${dividerColor}` }}>
            <div>
              <div className="text-[12px] font-medium text-primary-ios">显示设备真实图片</div>
              <div className="text-[10px] text-tertiary-ios">关闭后切换为 SF 极简线条图标</div>
            </div>
            <IosSwitch
              checked={settings.useRealDeviceImages}
              onChange={(useRealDeviceImages) => onPatchSettings({ useRealDeviceImages })}
            />
          </div>
        </div>

        {/* Monitoring */}
        <div className="lg-card p-3 space-y-2.5">
          <div className="text-[10px] font-semibold uppercase tracking-wider text-tertiary-ios">
            轮询与低电量预警
          </div>

          <LiquidSegmentedControl<string>
            layoutGroupId="refresh-seg"
            size="sm"
            value={String(settings.refreshIntervalSeconds)}
            onChange={(v) => onPatchSettings({ refreshIntervalSeconds: Number(v) })}
            options={REFRESH_OPTIONS}
          />

          <div className="flex items-center justify-between pt-1.5" style={{ borderTop: `1px solid ${dividerColor}` }}>
            <div>
              <div className="text-[12px] font-medium text-primary-ios">低电量胶囊提醒</div>
              <div className="text-[10px] text-tertiary-ios">≤ {settings.lowBatteryThreshold}% 时弹出提醒</div>
            </div>
            <IosSwitch
              checked={settings.lowBatteryAlertEnabled}
              onChange={(lowBatteryAlertEnabled) => onPatchSettings({ lowBatteryAlertEnabled })}
            />
          </div>

          <div className="flex items-center justify-between gap-2.5">
            <span className="text-[11px] text-secondary-ios shrink-0">预警阈值</span>
            <input
              type="range"
              min={10}
              max={40}
              step={5}
              value={settings.lowBatteryThreshold}
              onChange={(e) => onPatchSettings({ lowBatteryThreshold: Number(e.target.value) })}
              className="flex-1 accent-[#0A84FF] cursor-pointer h-1"
            />
            <span className="text-[11px] font-semibold tabular-nums text-primary-ios w-8 text-right">
              {settings.lowBatteryThreshold}%
            </span>
          </div>
        </div>

        {/* System & Diagnostics */}
        <div className="lg-card px-3 py-0.5 divide-y" style={{ borderColor: dividerColor }}>
          <div className="flex items-center justify-between py-2">
            <div>
              <div className="text-[12px] font-medium text-primary-ios">开机自动启动</div>
              <div className="text-[10px] text-tertiary-ios">随系统静默驻留右下角托盘</div>
            </div>
            <IosSwitch
              checked={settings.autoStart}
              onChange={(autoStart) => onPatchSettings({ autoStart })}
            />
          </div>

          <div className="flex items-center justify-between py-2" style={{ borderColor: dividerColor }}>
            <div>
              <div className="text-[12px] font-medium text-primary-ios">全局呼出快捷键</div>
              <div className="text-[10px] text-tertiary-ios">按 Alt + Shift + B 随时弹出/收起</div>
            </div>
            <IosSwitch
              checked={settings.globalHotkeyEnabled}
              onChange={(globalHotkeyEnabled) => onPatchSettings({ globalHotkeyEnabled })}
            />
          </div>

          <div className="flex items-center justify-between py-2" style={{ borderColor: dividerColor }}>
            <div>
              <div className="text-[12px] font-medium text-primary-ios">显示本机电池</div>
              <div className="text-[10px] text-tertiary-ios">笔记本电脑可一同显示主机电量</div>
            </div>
            <IosSwitch
              checked={settings.showSystemBattery}
              onChange={(showSystemBattery) => onPatchSettings({ showSystemBattery })}
            />
          </div>

          <div className="flex items-center justify-between py-2" style={{ borderColor: dividerColor }}>
            <div>
              <div className="text-[12px] font-medium text-primary-ios">演示数据预览</div>
              <div className="text-[10px] text-tertiary-ios">开启后显示虚拟演示设备</div>
            </div>
            <IosSwitch
              checked={settings.demoMode}
              onChange={(demoMode) => onPatchSettings({ demoMode })}
            />
          </div>

          <div className="flex items-center justify-between py-2" style={{ borderColor: dividerColor }}>
            <div>
              <div className="text-[12px] font-medium text-primary-ios">闲置深度销毁内核</div>
              <div className="text-[10px] text-tertiary-ios">关闭可保持随时零停顿瞬时秒开（推荐关闭）</div>
            </div>
            <IosSwitch
              checked={settings.lowMemoryAutoDispose}
              onChange={(lowMemoryAutoDispose) => onPatchSettings({ lowMemoryAutoDispose })}
            />
          </div>

          <button
            type="button"
            onClick={onOpenInspector}
            className="w-full flex items-center justify-between py-2 text-left cursor-pointer active:opacity-75"
            style={{ borderColor: dividerColor }}
          >
            <div className="flex items-center gap-2">
              <div
                className="w-6 h-6 rounded-md flex items-center justify-center"
                style={{ background: 'rgba(10, 132, 255, 0.18)', color: '#0A84FF' }}
              >
                <Cpu size={13} />
              </div>
              <div>
                <div className="text-[12px] font-medium text-primary-ios">USB HID 硬件诊断</div>
                <div className="text-[10px] text-tertiary-ios">查看接收器 VID/PID 与协议</div>
              </div>
            </div>
            <ChevronRight size={14} className="text-tertiary-ios" />
          </button>
        </div>

        <button
          type="button"
          onClick={onQuit}
          style={{ color: isDark ? '#FF453A' : '#D70015' }}
          className="lg-card lg-card-interactive w-full py-2 flex items-center justify-center gap-1.5 text-[12px] font-semibold cursor-pointer"
        >
          <Power size={13} />
          <span>退出 LiquidBattery</span>
        </button>
      </div>
    </motion.div>
  );
};
