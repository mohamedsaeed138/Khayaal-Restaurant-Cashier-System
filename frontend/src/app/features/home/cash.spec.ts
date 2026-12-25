import { cashChoices } from './cash';

describe('cashChoices', () => {
  it('offers the next round amounts above the total', () => {
    expect(cashChoices(375)).toEqual([380, 400, 500]);
    expect(cashChoices(55)).toEqual([60, 100, 200]);
    expect(cashChoices(3.25)).toEqual([4, 5, 10]);
    expect(cashChoices(1490)).toEqual([1500, 1600]);
  });
  it('never offers the total itself, or anything for an empty order', () => {
    expect(cashChoices(500)).toEqual([600]);
    expect(cashChoices(0)).toEqual([]);
  });
});
