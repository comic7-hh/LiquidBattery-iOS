import { useCallback, useRef } from 'react';

/**
 * Updates CSS custom properties (--mx, --my, --sheen-opacity) directly on the DOM element
 * to drive iOS 26 Liquid Glass pointer-following specular highlights with zero React re-renders.
 */
export function usePointerSpecular<T extends HTMLElement>() {
  const ref = useRef<T | null>(null);

  const onPointerMove = useCallback((e: React.PointerEvent<T>) => {
    const el = ref.current;
    if (!el) return;
    const rect = el.getBoundingClientRect();
    el.style.setProperty('--mx', `${(e.clientX - rect.left).toFixed(0)}px`);
    el.style.setProperty('--my', `${(e.clientY - rect.top).toFixed(0)}px`);
    el.style.setProperty('--sheen-opacity', '1');
  }, []);

  const onPointerLeave = useCallback(() => {
    const el = ref.current;
    if (!el) return;
    el.style.setProperty('--sheen-opacity', '0');
  }, []);

  return { ref, onPointerMove, onPointerLeave };
}
