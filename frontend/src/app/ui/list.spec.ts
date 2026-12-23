import { localInput } from '../features/booking';
import { periodRange } from './list';

describe('periodRange', () => {
  // Wednesday 23 December 2026, 15:30 local time
  const now = new Date(2026, 11, 23, 15, 30);
  const local = (iso?: string) => localInput(new Date(iso!));

  it('covers whole local days', () => {
    const { from, to } = periodRange('today', now);
    expect([local(from), local(to)]).toEqual(['2026-12-23T00:00', '2026-12-24T00:00']);
  });
  it('starts the week on Saturday', () => {
    const { from, to } = periodRange('week', now);
    expect([local(from), local(to)]).toEqual(['2026-12-19T00:00', '2026-12-26T00:00']);
    expect(local(periodRange('week', new Date(2026, 11, 26, 9)).from)).toBe('2026-12-26T00:00');
  });
  it('covers the whole month across a year end', () => {
    const { from, to } = periodRange('month', now);
    expect([local(from), local(to)]).toEqual(['2026-12-01T00:00', '2027-01-01T00:00']);
  });
});
