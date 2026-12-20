// Inline styles share the same sizing basis as director-viewport.ts.
export function directorLength(width: number) {
  return 'calc(' + width + ' * var(--dir-cqw, 1cqw))'
}
