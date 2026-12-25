import { TestBed } from '@angular/core/testing';
import { SETTINGS } from '../../../testing';
import { I18n } from '../../core/i18n';
import { MenuItem } from '../../core/models';
import { Order } from './order';

const item = (id: number, price: number) => ({ id, price, name: `Item ${id}` }) as MenuItem;
function make() {
  TestBed.resetTestingModule();
  TestBed.configureTestingModule({ providers: [Order] });
  TestBed.inject(I18n).settings.set(SETTINGS);
  const order = TestBed.inject(Order);
  order.menu.set([item(1, 0.1), item(2, 0.2), item(3, 35)]);
  return order;
}

describe('Order', () => {
  beforeEach(() => localStorage.clear());

  it('adds up decimals exactly', () => {
    const order = make();
    order.add(1); order.add(2);
    expect(order.total()).toBe(0.3);
    order.set(3, 3);
    expect([order.total(), order.count()]).toEqual([105.3, 5]);
  });

  it('survives a refresh with the same key, so a retried save stays one bill', () => {
    const before = make();
    before.add(3, 2);
    const key = before.draft().idempotencyKey;
    const after = make();
    expect(after.draft()).toEqual({ idempotencyKey: key, lines: [{ menuItemId: 3, quantity: 2 }] });
    after.clear();
    expect(after.draft().idempotencyKey).not.toBe(key);
  });

  it('is one order in two windows, and empty in both once it is saved', () => {
    const here = make();
    here.add(3);
    localStorage.setItem('khayaal.order', JSON.stringify({ key: 'shared', lines: { 3: 2 } }));
    dispatchEvent(new StorageEvent('storage', { key: 'khayaal.order' }));
    expect(here.draft()).toEqual({ idempotencyKey: 'shared', lines: [{ menuItemId: 3, quantity: 2 }] });
    localStorage.removeItem('khayaal.order');
    dispatchEvent(new StorageEvent('storage', { key: 'khayaal.order' }));
    expect(here.count()).toBe(0);
  });

  it('never holds a negative, broken or huge quantity', () => {
    const order = make();
    order.set(1, -4); order.set(2, NaN); order.set(3, 99999);
    expect(order.lines().map((l) => l.quantity)).toEqual([1000]);
    order.set(3, 0);
    expect(order.count()).toBe(0);
  });

  it('drops items that left the menu', () => {
    const order = make();
    order.add(1); order.add(3);
    order.menu.set([item(3, 35)]);
    expect([order.prune(), order.prune(), order.count()]).toEqual([true, false, 1]);
  });
});
