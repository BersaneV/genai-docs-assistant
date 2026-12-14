import { TestBed } from '@angular/core/testing';
import { Comparison } from './comparison';
it('changes the three recorded rankings without requesting a live evaluation', () => {
  const f = TestBed.createComponent(Comparison);
  f.detectChanges();
  const root = f.nativeElement as HTMLElement;
  const picker = root.querySelector('select')!;
  expect(picker.options.length).toBe(3);
  expect(root.querySelectorAll('progress').length).toBe(3);
  expect(root.textContent).toContain('40/54');
  picker.value = 'qwen3-embedding:0.6b';
  picker.dispatchEvent(new Event('change'));
  f.detectChanges();
  expect(root.textContent).not.toContain('40/54');
  expect(root.textContent).toContain('53/54');
  expect(root.textContent).toContain('10/10');
});
