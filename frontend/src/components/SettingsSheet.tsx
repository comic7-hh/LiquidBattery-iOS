import React from 'react';
import { motion } from 'framer-motion';
import {
  Bell,
  Check,
  ChevronLeft,
  ChevronRight,
  Cpu,
  Layers,
  Power,
  Sparkles,
  Volume2,
} from 'lucide-react';
import { APPLE_ACCENT_PALETTE, AppSettings, GlassStyle, ThemeMode } from '../types/device';
import { IosSwitch, LiquidCapsuleButton, LiquidSegmentedControl } from './IosControls';

interface SettingsSheetProps {
  settings: AppSettings;
  isDark: boolean;
  hiddenCount: number;
  unsupportedCount: number;
  onBack: () => void;
  onPatchSettings: (patch: Partial<AppSettings>) => void;
  onTestSound: (kind: 'low_one_hour' | 'charge_start' | 'charge_full') => void;
  onOpenAllDevices: () => void;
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
  hiddenCount,
  unsupportedCount,
  onBack,
  onPatchSettings,
  onTestSound,
  onOpenAllDevices,
  onOpenInspector,
  onQuit,
}) => {
  const dividerColor = isDark ? 'rgba(255,255,255,0.08)' : 'rgba(15,23,42,0.07)';

  return (
    <motion.div
      key="settings-sheet"
      initial={{ x: '100%', opacity: 0.45 }}
      animate={{ x: 0, opacity: 1 }}
      exit={{ x: '100%', opacity: 0.2 }}
      transition={{ type: 'spring', stiffness: 420, damping: 35, mass: 0.82 }}
      className="lg-sheet-surface flex flex-col px-3.5 pt-3 pb-3"
    >
      <div className="flex items-center justify-between mb-2">
        <LiquidCapsuleButton onClick={onBack} className="h-7 pl-1.5 pr-2.5 gap-0.5 text-[12px] font-medium">
          <ChevronLeft size={15} strokeWidth={2.3} />
          <span>完成</span>
        </LiquidCapsuleButton>
        <span className="text-[12.5px] font-semibold text-primary-ios">设置</span>
        <div className="w-12" />
      </div>

      <div className="ios-scroll flex-1 pr-0.5 space-y-2.5">
        {/* Appearance & Accent Color */}
        <div className="lg-card p-3 space-y-2.5">
          <div className="flex items-center gap-1 text-[10px] font-semibold uppercase tracking-wider text-tertiary-ios">
            <Sparkles size={11} />
            <span>外观、主题与强调色</span>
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

          {/* Accent Color Swatches + Custom Color Picker */}
          <div className="pt-1.5 space-y-1.5" style={{ borderTop: `1px solid ${dividerColor}` }}>
            <div className="flex items-center justify-between">
              <span className="text-[11.5px] font-medium text-primary-ios">强调色</span>
              <span className="text-[10px] tabular-nums text-tertiary-ios uppercase">
                {settings.accentColor}
              </span>
            </div>

            <div className="flex items-center justify-between gap-1">
              {APPLE_ACCENT_PALETTE.map((swatch) => {
                const active = settings.accentColor.toLowerCase() === swatch.hex.toLowerCase();
                return (
                  <button
                    key={swatch.hex}
                    type="button"
                    title={swatch.label}
                    onClick={() => onPatchSettings({ accentColor: swatch.hex })}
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

              {/* Custom HTML5 Color Picker Circle */}
              <label
                title="自定义任意强调色"
                className="relative w-6 h-6 rounded-full cursor-pointer overflow-hidden flex items-center justify-center"
                style={{
                  background: 'conic-gradient(#FF375F, #FF9F0A, #30D158, #0A84FF, #BF5AF2, #FF375F)',
                  boxShadow: !APPLE_ACCENT_PALETTE.some(
                    (s) => s.hex.toLowerCase() === settings.accentColor.toLowerCase(),
                  )
                    ? `0 0 0 2px ${isDark ? '#1c1f29' : '#ffffff'}, 0 0 0 3.5px ${settings.accentColor}`
                    : undefined,
                }}
              >
                <input
                  type="color"
                  value={settings.accentColor}
                  onChange={(e) => onPatchSettings({ accentColor: e.target.value })}
                  className="opacity-0 absolute inset-0 cursor-pointer"
                />
              </label>
            </div>
          </div>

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

        {/* Notifications & Soft Chimes */}
        <div className="lg-card p-3 space-y-2">
          <div className="flex items-center gap-1 text-[10px] font-semibold uppercase tracking-wider text-tertiary-ios">
            <Bell size={11} />
            <span>通知与柔和提示音</span>
          </div>

          <div className="flex items-center justify-between py-0.5">
            <div>
              <div className="text-[12px] font-medium text-primary-ios">电量耗尽前约 1 小时提醒</div>
              <div className="text-[10px] text-tertiary-ios">
                优先按实际续航估算，无历史时 ≤ {settings.lowBatteryThreshold}% 触发
              </div>
            </div>
            <IosSwitch
              checked={settings.notifyLowOneHour}
              onChange={(v) =>
                onPatchSettings({ notifyLowOneHour: v, lowBatteryAlertEnabled: v })
              }
            />
          </div>

          {settings.notifyLowOneHour && (
            <div className="flex items-center justify-between gap-2 pb-1">
              <span className="text-[10.5px] text-secondary-ios shrink-0">兜底阈值</span>
              <input
                type="range"
                min={10}
                max={40}
                step={5}
                value={settings.lowBatteryThreshold}
                onChange={(e) => onPatchSettings({ lowBatteryThreshold: Number(e.target.value) })}
                style={{ accentColor: 'var(--ios-accent)' }}
                className="flex-1 cursor-pointer h-1"
              />
              <span className="text-[10.5px] font-semibold tabular-nums text-primary-ios w-8 text-right">
                {settings.lowBatteryThreshold}%
              </span>
            </div>
          )}

          <div className="flex items-center justify-between pt-2" style={{ borderTop: `1px solid ${dividerColor}` }}>
            <div>
              <div className="text-[12px] font-medium text-primary-ios">开始充电时提醒</div>
              <div className="text-[10px] text-tertiary-ios">接入电源瞬间弹出灵动胶囊</div>
            </div>
            <IosSwitch
              checked={settings.notifyChargeStart}
              onChange={(notifyChargeStart) => onPatchSettings({ notifyChargeStart })}
            />
          </div>

          <div className="flex items-center justify-between pt-2" style={{ borderTop: `1px solid ${dividerColor}` }}>
            <div>
              <div className="text-[12px] font-medium text-primary-ios">电量充满时提醒</div>
              <div className="text-[10px] text-tertiary-ios">充至 100% 时温柔提醒拔线</div>
            </div>
            <IosSwitch
              checked={settings.notifyChargeFull}
              onChange={(notifyChargeFull) => onPatchSettings({ notifyChargeFull })}
            />
          </div>

          <div className="pt-2 space-y-2" style={{ borderTop: `1px solid ${dividerColor}` }}>
            <div className="flex items-center justify-between">
              <div className="flex items-center gap-1.5">
                <Volume2 size={13} style={{ color: 'var(--ios-accent)' }} />
                <div>
                  <div className="text-[12px] font-medium text-primary-ios">柔和提示音</div>
                  <div className="text-[10px] text-tertiary-ios">内置 Apple 风格泛音和弦</div>
                </div>
              </div>
              <IosSwitch
                checked={settings.soundEnabled}
                onChange={(soundEnabled) => onPatchSettings({ soundEnabled })}
              />
            </div>

            <div className="flex items-center gap-1.5">
              {(
                [
                  { kind: 'low_one_hour', label: '试听低电' },
                  { kind: 'charge_start', label: '试听充电' },
                  { kind: 'charge_full', label: '试听充满' },
                ] as const
              ).map((item) => (
                <button
                  key={item.kind}
                  type="button"
                  onClick={() => onTestSound(item.kind)}
                  className="flex-1 py-1 rounded-full text-[10px] font-medium cursor-pointer active:scale-95 transition-transform"
                  style={{
                    background: 'var(--ios-accent-soft)',
                    color: 'var(--ios-accent)',
                  }}
                >
                  {item.label}
                </button>
              ))}
            </div>
          </div>
        </div>

        {/* Polling & System */}
        <div className="lg-card p-3 space-y-2">
          <div className="text-[10px] font-semibold uppercase tracking-wider text-tertiary-ios">
            同步频率与任务栏体验
          </div>

          <LiquidSegmentedControl<string>
            layoutGroupId="refresh-seg"
            size="sm"
            value={String(settings.refreshIntervalSeconds)}
            onChange={(v) => onPatchSettings({ refreshIntervalSeconds: Number(v) })}
            options={REFRESH_OPTIONS}
          />

          <div className="divide-y pt-1" style={{ borderColor: dividerColor }}>
            <div className="flex items-center justify-between py-2">
              <div>
                <div className="text-[12px] font-medium text-primary-ios">悬停托盘图标速览全部设备</div>
                <div className="text-[10px] text-tertiary-ios">无需点击，鼠标停在图标上直接查看</div>
              </div>
              <IosSwitch
                checked={settings.hoverPeekEnabled}
                onChange={(hoverPeekEnabled) => onPatchSettings({ hoverPeekEnabled })}
              />
            </div>

            <div className="flex items-center justify-between py-2" style={{ borderColor: dividerColor }}>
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
                <div className="text-[10px] text-tertiary-ios">开启后显示虚拟演示外设与曲线</div>
              </div>
              <IosSwitch
                checked={settings.demoMode}
                onChange={(demoMode) => onPatchSettings({ demoMode })}
              />
            </div>

            <div className="flex items-center justify-between py-2" style={{ borderColor: dividerColor }}>
              <div>
                <div className="text-[12px] font-medium text-primary-ios">闲置深度销毁内核</div>
                <div className="text-[10px] text-tertiary-ios">保持关闭可实现零延迟瞬时秒开</div>
              </div>
              <IosSwitch
                checked={settings.lowMemoryAutoDispose}
                onChange={(lowMemoryAutoDispose) => onPatchSettings({ lowMemoryAutoDispose })}
              />
            </div>

            <button
              type="button"
              onClick={onOpenAllDevices}
              className="w-full flex items-center justify-between py-2 text-left cursor-pointer active:opacity-75"
              style={{ borderColor: dividerColor }}
            >
              <div className="flex items-center gap-2">
                <div
                  className="w-6 h-6 rounded-md flex items-center justify-center"
                  style={{ background: 'var(--ios-accent-soft)', color: 'var(--ios-accent)' }}
                >
                  <Layers size={13} />
                </div>
                <div>
                  <div className="text-[12px] font-medium text-primary-ios">所有设备管理</div>
                  <div className="text-[10px] text-tertiary-ios">
                    已移除 {hiddenCount} 台 · 未支持 {unsupportedCount} 台
                  </div>
                </div>
              </div>
              <ChevronRight size={14} className="text-tertiary-ios" />
            </button>

            <button
              type="button"
              onClick={onOpenInspector}
              className="w-full flex items-center justify-between py-2 text-left cursor-pointer active:opacity-75"
              style={{ borderColor: dividerColor }}
            >
              <div className="flex items-center gap-2">
                <div
                  className="w-6 h-6 rounded-md flex items-center justify-center"
                  style={{ background: 'rgba(48, 209, 88, 0.16)', color: '#30D158' }}
                >
                  <Cpu size={13} />
                </div>
                <div>
                  <div className="text-[12px] font-medium text-primary-ios">USB HID 底层报文诊断</div>
                  <div className="text-[10px] text-tertiary-ios">查看全部接口 VID/PID 与 UsagePage</div>
                </div>
              </div>
              <ChevronRight size={14} className="text-tertiary-ios" />
            </button>
          </div>
        </div>

        <button
          type="button"
          onClick={onQuit}
          style={{ color: isDark ? '#FF453A' : '#D70015' }}
          className="lg-card w-full py-2 flex items-center justify-center gap-1.5 text-[12px] font-semibold cursor-pointer active:scale-[0.98]"
        >
          <Power size={13} />
          <span>退出 LiquidBattery</span>
        </button>
      </div>
    </motion.div>
  );
};
