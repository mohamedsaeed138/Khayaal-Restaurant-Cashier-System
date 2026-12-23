import { TestBed } from '@angular/core/testing';
import { Theme } from './theme';

describe('Theme', () => {
  beforeEach(() => localStorage.clear());
  it('starts dark, also when the saved value is unknown', () => {
    localStorage.setItem('khayaal.theme', 'pink');
    expect(TestBed.inject(Theme).choice()).toBe('dark');
  });
  it('saves the choice and tells the page to apply it', () => {
    let told = 0;
    addEventListener('khayaal:theme', () => told++, { once: true });
    TestBed.inject(Theme).use('light');
    expect([TestBed.inject(Theme).choice(), localStorage.getItem('khayaal.theme'), told]).toEqual(['light', 'light', 1]);
  });
});
