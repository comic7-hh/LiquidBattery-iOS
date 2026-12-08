import React, { useId, useMemo, useState } from 'react';
import { Activity, Clock, Zap } from 'lucide-react';
import {
  BatteryHistoryPoint,
  DeviceHistoryPayload,
  formatHoursLabel,
  formatMinutesCompact,
} from '../types/device';

interface BatteryHistoryChartProps {
  history: DeviceHistoryPayload | null;
  accentHex?: string | null;
  isCharging: boolean;
  isDark: boolean;
}

type RangeKey = '24h' | '7d';

export const BatteryHistoryChart: React.FC<BatteryHistoryChartProps> = ({
  history,
  accentHex,
  isCharging,
  isDark,
}) => {
  const [range, setRange] = useState<RangeKey>('24h');
  const [hoverIdx, setHoverIdx] = useState<number | null>(null);
  const gradId = useId();

  const lineColor = accentHex?.trim().startsWith('#') ? accentHex.trim() : '#30D158';

  const filteredPoints = useMemo<BatteryHistoryPoint[]>(() => {
    const pts = history?.points ?? [];
    if (pts.length === 0) return [];
    const nowSec = pts[pts.length - 1].t;
    const span = range === '24h' ? 24 * 3600 : 7 * 24 * 3600;
    const slice = pts.filter((p) => p.t >= nowSec - span);
    return slice.length >= 2 ? slice : pts.slice(-24);
  }, [history, range]);

  const chart = useMemo(() => {
    const W = 256;
    const H = 74;
    const padX = 6;
    const padY = 8;
    const innerW = W - padX * 2;
    const innerH = H - padY * 2;

    if (filteredPoints.length < 2) {
      return { W, H, coords: [] as { x: number; y: number; pt: BatteryHistoryPoint }[], linePath: '', areaPath: '' };
    }

    const minT = filteredPoints[0].t;
    const maxT = Math.max(minT + 60, filteredPoints[filteredPoints.length - 1].t);

    const coords = filteredPoints.map((pt) => {
      const rx = (pt.t - minT) / (maxT - minT);
      const ry = 1 - Math.max(0, Math.min(100, pt.p)) / 100;
      return {
        x: padX + rx * innerW,
        y: padY + ry * innerH,
        pt,
      };
    });

    // Smooth monotonic-ish quadratic curve
    let linePath = `M ${coords[0].x.toFixed(1)} ${coords[0].y.toFixed(1)}`;
    for (let i = 1; i < coords.length; i++) {
      const prev = coords[i - 1];
      const cur = coords[i];
      const midX = ((prev.x + cur.x) / 2).toFixed(1);
      const midY = ((prev.y + cur.y) / 2).toFixed(1);
      linePath += ` Q ${prev.x.toFixed(1)} ${prev.y.toFixed(1)}, ${midX} ${midY}`;
    }
    const last = coords[coords.length - 1];
    linePath += ` L ${last.x.toFixed(1)} ${last.y.toFixed(1)}`;

    const baseLineY = (H - padY + 4).toFixed(1);
    const areaPath = `${linePath} L ${last.x.toFixed(1)} ${baseLineY} L ${coords[0].x.toFixed(1)} ${baseLineY} Z`;

    return { W, H, coords, linePath, areaPath };
  }, [filteredPoints]);

  const activePoint = hoverIdx !== null && chart.coords[hoverIdx] ? chart.coords[hoverIdx] : null;

  const fullLabel = formatHoursLabel(history?.estimatedFullHours);
  const remainCompact = !isCharging ? formatMinutesCompact(history?.estimatedRemainingMinutes) : null;

  const formatPtTime = (unixSec: number) => {
    const d = new Date(unixSec * 1000);
    if (range === '24h') {
      return d.toLocaleTimeString('zh-CN', { hour: '2-digit', minute: '2-digit' });
    }
    return `${d.getMonth() + 1}/${d.getDate()} ${String(d.getHours()).padStart(2, '0')}:00`;
  };

  return (
    <div className="lg-card p-2.5 space-y-2">
      {/* Header + 24h / 7d Switch */}
      <div className="flex items-center justify-between">
        <div className="flex items-center gap-1 text-[10px] font-semibold uppercase tracking-wider text-tertiary-ios">
          <Activity size={11} />
          <span>电量历史与续航预测</span>
        </div>

        <div
          className="inline-flex items-center rounded-full p-0.5 text-[9.5px] font-medium"
          style={{ background: isDark ? 'rgba(0,0,0,0.28)' : 'rgba(15,23,42,0.07)' }}
        >
          {(['24h', '7d'] as RangeKey[]).map((key) => {
            const active = range === key;
            return (
              <button
                key={key}
                type="button"
                onClick={() => {
                  setRange(key);
                  setHoverIdx(null);
                }}
                className="px-2 py-0.5 rounded-full cursor-pointer transition-colors"
                style={{
                  background: active ? 'var(--ios-accent)' : 'transparent',
                  color: active ? '#fff' : undefined,
                }}
              >
                {key === '24h' ? '24小时' : '7天'}
              </button>
            );
          })}
        </div>
      </div>

      {/* Interactive SVG Area Chart */}
      {chart.coords.length >= 2 ? (
        <div className="relative">
          <div className="flex items-center justify-between text-[10px] text-tertiary-ios mb-1 px-0.5 h-3.5">
            {activePoint ? (
              <>
                <span className="text-primary-ios font-semibold tabular-nums">
                  {formatPtTime(activePoint.pt.t)} · {activePoint.pt.p}%
                </span>
                <span style={{ color: activePoint.pt.c ? '#30D158' : undefined }}>
                  {activePoint.pt.c ? '⚡ 充电时段' : '无线使用中'}
                </span>
              </>
            ) : (
              <>
                <span>100%</span>
                <span>
                  {history?.activeBurnRatePerHour
                    ? `活跃耗电约 ${history.activeBurnRatePerHour}%/时`
                    : `已记录 ${filteredPoints.length} 个采样点`}
                </span>
              </>
            )}
          </div>

          <svg
            viewBox={`0 0 ${chart.W} ${chart.H}`}
            className="w-full h-[76px] overflow-visible cursor-crosshair"
            onMouseLeave={() => setHoverIdx(null)}
            onMouseMove={(e) => {
              const rect = e.currentTarget.getBoundingClientRect();
              const relX = ((e.clientX - rect.left) / rect.width) * chart.W;
              let best = 0;
              let bestDist = Infinity;
              for (let i = 0; i < chart.coords.length; i++) {
                const dist = Math.abs(chart.coords[i].x - relX);
                if (dist < bestDist) {
                  bestDist = dist;
                  best = i;
                }
              }
              setHoverIdx(best);
            }}
          >
            <defs>
              <linearGradient id={gradId} x1="0" y1="0" x2="0" y2="1">
                <stop offset="0%" stopColor={lineColor} stopOpacity={isDark ? 0.36 : 0.28} />
                <stop offset="100%" stopColor={lineColor} stopOpacity={0.0} />
              </linearGradient>
            </defs>

            {/* Subtle horizontal reference grid (50% & 20%) */}
            {[0.5, 0.8].map((ratio) => {
              const gy = 8 + ratio * (chart.H - 16);
              return (
                <line
                  key={ratio}
                  x1={6}
                  y1={gy}
                  x2={chart.W - 6}
                  y2={gy}
                  stroke={isDark ? 'rgba(255,255,255,0.08)' : 'rgba(15,23,42,0.08)'}
                  strokeDasharray="2.5 3"
                  strokeWidth={1}
                />
              );
            })}

            <path d={chart.areaPath} fill={`url(#${gradId})`} />
            <path
              d={chart.linePath}
              fill="none"
              stroke={lineColor}
              strokeWidth={2.1}
              strokeLinecap="round"
              strokeLinejoin="round"
            />

            {/* Highlight charging segments */}
            {chart.coords.map(
              (c, idx) =>
                c.pt.c && (
                  <circle
                    key={`chg-${idx}`}
                    cx={c.x}
                    cy={c.y}
                    r={2.1}
                    fill="#30D158"
                    stroke={isDark ? '#141720' : '#ffffff'}
                    strokeWidth={1}
                  />
                ),
            )}

            {/* Hover crosshair */}
            {activePoint && (
              <>
                <line
                  x1={activePoint.x}
                  y1={6}
                  x2={activePoint.x}
                  y2={chart.H - 4}
                  stroke={isDark ? 'rgba(255,255,255,0.3)' : 'rgba(15,23,42,0.22)'}
                  strokeDasharray="2 2"
                  strokeWidth={1}
                />
                <circle
                  cx={activePoint.x}
                  cy={activePoint.y}
                  r={3.8}
                  fill={activePoint.pt.c ? '#30D158' : lineColor}
                  stroke="#ffffff"
                  strokeWidth={1.6}
                />
              </>
            )}
          </svg>
        </div>
      ) : (
        <div
          className="rounded-xl py-3 px-2.5 text-center text-[10.5px] text-secondary-ios"
          style={{ background: isDark ? 'rgba(0,0,0,0.20)' : 'rgba(15,23,42,0.04)' }}
        >
          正在持续记录电量曲线（已采集 {history?.points.length ?? 0} 个点），无线使用数分钟后将自动绘制曲线与续航估算
        </div>
      )}

      {/* Endurance Summary Pills */}
      <div className="grid grid-cols-2 gap-1.5 pt-0.5">
        <div
          className="rounded-xl px-2.5 py-1.5 flex items-center gap-1.5"
          style={{ background: isDark ? 'rgba(255,255,255,0.06)' : 'rgba(15,23,42,0.045)' }}
        >
          <Zap size={12} className="shrink-0" style={{ color: '#30D158' }} />
          <div className="min-w-0">
            <div className="text-[9px] text-tertiary-ios">充满一次预计可用</div>
            <div className="text-[11px] font-semibold text-primary-ios truncate tabular-nums">
              {fullLabel ?? '学习样本中…'}
            </div>
          </div>
        </div>

        <div
          className="rounded-xl px-2.5 py-1.5 flex items-center gap-1.5"
          style={{ background: isDark ? 'rgba(255,255,255,0.06)' : 'rgba(15,23,42,0.045)' }}
        >
          <Clock size={12} className="shrink-0" style={{ color: 'var(--ios-accent)' }} />
          <div className="min-w-0">
            <div className="text-[9px] text-tertiary-ios">当前预计剩余</div>
            <div className="text-[11px] font-semibold text-primary-ios truncate tabular-nums">
              {isCharging ? '充电中' : remainCompact ? `约 ${remainCompact}` : '待放电评估'}
            </div>
          </div>
        </div>
      </div>
    </div>
  );
};
