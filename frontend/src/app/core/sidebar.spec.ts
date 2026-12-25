import { TestBed } from '@angular/core/testing';
import { Sidebar } from './sidebar';

const fresh = () => { TestBed.resetTestingModule(); return TestBed.inject(Sidebar); };

describe('Sidebar', () => {
  beforeEach(() => localStorage.clear());
  it('starts full, also when the saved value is unknown', () => {
    localStorage.setItem('khayaal.sidebar', 'tiny');
    expect([fresh().compact(), fresh().hidden()]).toEqual([false, false]);
  });
  it('comes back after a refresh in the size it had when it was hidden', () => {
    const before = fresh();
    before.toggle('compact'); before.toggle('hidden');
    const after = fresh();
    expect([after.compact(), after.hidden()]).toEqual([true, true]);
    after.toggle('hidden');
    expect([fresh().compact(), fresh().hidden()]).toEqual([true, false]);
  });
  it('follows a change made in another window', () => {
    const sidebar = fresh();
    localStorage.setItem('khayaal.sidebar', 'compact');
    dispatchEvent(new StorageEvent('storage', { key: 'khayaal.sidebar' }));
    expect(sidebar.compact()).toBe(true);
  });
});
