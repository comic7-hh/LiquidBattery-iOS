import React, { useEffect, useState } from 'react';
import { animate, useMotionValue } from 'framer-motion';

interface AnimatedNumberProps {
  value: number;
  suffix?: string;
  className?: string;
}

/**
 * Smooth spring-interpolated tabular numeric counter modeled after iOS Live Activities.
 */
export const AnimatedNumber: React.FC<AnimatedNumberProps> = ({ value, suffix = '', className = '' }) => {
  const mv = useMotionValue(value);
  const [display, setDisplay] = useState(Math.round(value));

  useEffect(() => {
    const controls = animate(mv, value, {
      type: 'spring',
      stiffness: 260,
      damping: 26,
      mass: 0.7,
      onUpdate: (latest) => setDisplay(Math.round(latest)),
    });
    return () => controls.stop();
  }, [value, mv]);

  return (
    <span className={`tabular-nums ${className}`}>
      {display}
      {suffix}
    </span>
  );
};
