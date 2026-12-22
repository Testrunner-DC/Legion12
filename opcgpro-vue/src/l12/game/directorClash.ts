export const CAST_SIDES = ['左方', '右方'] as const;

export type ClashKind = 'duel' | 'held' | 'broken' | 'block' | 'hit' | 'repeated' | 'lastFront' | 'reinforce';

const TEMPLATES: Record<ClashKind, string[]> = {
  duel: [
    '{a}向{t}发起进攻',
    '{s}的{a}攻向{t}',
    '{a}这次进攻，目标是{t}',
  ],
  held: [
    '{a}没能击破{t}',
    '{t}顶住了{a}的进攻，未被击破',
    '{a}这一击，{t}扛住了',
  ],
  broken: [
    '{a}击破{t}',
    '{t}被{a}击破',
    '这次交锋，{a}击破了{t}',
  ],
  block: [
    '{s}挡住了{a}',
    '{a}这一击被挡住了',
    '{s}挡住了{a}的进攻',
  ],
  hit: [
    '{a}这一击打到了主宰',
    '这次没能挡住，{a}打中了主宰',
    '{s}的{a}击中了对方主宰',
  ],
  repeated: [
    '{a}再次向主宰发起进攻',
    '{a}本回合再度攻向主宰',
    '{s}的{a}又一次进攻主宰',
  ],
  lastFront: [
    '{t}被击破，{s}的前排空了',
    '{t}被击破，{s}前排失守',
    '{t}被击破，{s}前排被清空',
  ],
  reinforce: [
    '{a}登场，补上了{s}的前排',
    '{s}的前排有了军团，登场的是{a}',
    '{s}派出{a}，补上前排的空位',
  ],
};

export function createClash(random: () => number = Math.random) {
  const last = new Map<ClashKind, number>();
  const clean = (value: unknown): string | undefined => {
    if (typeof value !== 'string') return undefined;
    const trimmed = value.replace(/\s+/g, ' ').trim();
    return trimmed ? trimmed : undefined;
  };

  const sideWord = (side: number): string | undefined => {
    return side === 0 || side === 1 ? CAST_SIDES[side] : undefined;
  };

  const render = (kind: ClashKind, values: Record<string, string>): string | undefined => {
    const list = TEMPLATES[kind];
    if (!list || list.length === 0) return undefined;
    const raw = random();
    const r = Number.isFinite(raw) ? Math.min(0.999999999, Math.max(0, raw)) : 0;
    const prev = last.get(kind);
    const index = prev === undefined ? Math.floor(r * list.length) : (prev + 1 + Math.floor(r * (list.length - 1))) % list.length;

    const text = list[index].replace(/\{(\w+)\}/g, (_, key: string) => values[key] ?? '');
    if (text.length >= 64) return undefined;
    last.set(kind, index);
    return text + '。';
  };

  const line = (kind: ClashKind, side: number, actor?: string, target?: string): string | undefined => {
    const s = sideWord(side);
    if (!s || !Object.hasOwn(TEMPLATES, kind)) return undefined;

    if (kind === 'duel' || kind === 'held' || kind === 'broken') {
      const a = clean(actor);
      const t = clean(target);
      if (!a || !t) return undefined;
      return render(kind, { a, t, s });
    }

    if (kind === 'lastFront') {
      const t = clean(target);
      if (!t) return undefined;
      return render(kind, { t, s });
    }

    const a = clean(actor);
    if (!a) return undefined;
    return render(kind, { a, s });
  };

  const reset = (): void => { last.clear(); };

  return { reset, line };
}
