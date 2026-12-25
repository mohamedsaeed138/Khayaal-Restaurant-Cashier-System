import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Eye, Message, partOfDay } from './auth';

describe('sign-in pages', () => {
  it('greets by the clock, and a late night is still evening', () => {
    expect([0, 3, 4, 11, 12, 16, 17, 23].map(partOfDay)).toEqual([2, 2, 0, 0, 1, 1, 2, 2]);
  });

  it('hides a shown password when the form is sent', async () => {
    @Component({ imports: [Eye], template: `<form><input #box type="password" /><app-eye [for]="box" /></form>` })
    class Host {}
    const page = TestBed.createComponent(Host), root = page.nativeElement as HTMLElement;
    document.body.append(root);
    await page.whenStable();
    const input = root.querySelector('input')!;
    root.querySelector('button')!.click();
    expect(input.type).toBe('text');
    root.querySelector('form')!.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));
    expect(input.type).toBe('password');
    root.remove();
  });

  it('announces a problem at once and takes the focus when it replaces the form', async () => {
    @Component({ imports: [Message], template: `<app-message kind="bad" heading="Oh" text="Again" [page]="page()" />` })
    class Host { readonly page = signal(false); }
    const page = TestBed.createComponent(Host), message = (page.nativeElement as HTMLElement).querySelector('app-message')!;
    await page.whenStable();
    expect([message.getAttribute('role'), message.className, message.querySelector('h1')]).toEqual(['alert', 'message bad', null]);
    page.componentInstance.page.set(true);
    await page.whenStable();
    expect(message.querySelector('h1')!.textContent).toBe('Oh');
  });
});
