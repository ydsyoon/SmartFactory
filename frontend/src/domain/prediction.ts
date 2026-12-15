export interface BatterySample {
  at: number;
  battery: number;
}

export interface BatteryForecast {
  /** 시간당 감소량(%). 양수면 소모 중. */
  drainPerHour: number;
  /** 임계치(기본 20%)에 도달할 예상 시각(ms). 소모가 없거나 표본이 부족하면 null. */
  thresholdAt: number | null;
}

/**
 * 최소제곱 선형회귀로 배터리 소모 추세를 구한다.
 * 표본이 3개 미만이거나 관측 구간이 1분 미만이면 예측하지 않는다.
 */
export function forecastBattery(samples: readonly BatterySample[], threshold = 20): BatteryForecast | null {
  if (samples.length < 3) return null;
  const first = samples[0]!;
  const last = samples[samples.length - 1]!;
  if (last.at - first.at < 60_000) return null;

  const n = samples.length;
  const hours = samples.map((s) => (s.at - first.at) / 3_600_000);
  const meanX = hours.reduce((a, b) => a + b, 0) / n;
  const meanY = samples.reduce((a, s) => a + s.battery, 0) / n;
  let num = 0;
  let den = 0;
  samples.forEach((s, i) => {
    const dx = hours[i]! - meanX;
    num += dx * (s.battery - meanY);
    den += dx * dx;
  });
  if (den === 0) return null;
  const slope = num / den;
  const drainPerHour = -slope;
  if (drainPerHour <= 0) return { drainPerHour: Math.max(0, drainPerHour), thresholdAt: null };

  const current = last.battery;
  if (current <= threshold) return { drainPerHour, thresholdAt: last.at };
  const hoursLeft = (current - threshold) / drainPerHour;
  return { drainPerHour, thresholdAt: last.at + hoursLeft * 3_600_000 };
}
