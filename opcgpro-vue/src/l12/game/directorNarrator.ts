export type Side = {
  front: number;
  back: number;
  ready: number;
  power: number;
  hidden: boolean;
  hand?: number;
};

type Out = { priority: number; options: string[] };
type Pair = [string, string];
type Candidate = { topic: string; rank: number; pair: Pair };
type Kind = 'attack' | 'master' | 'block' | 'defeat' | 'tactic' | 'deploy' | 'storm';
type SceneKind = 'intro' | 'standby' | 'draft' | 'win' | 'zero' | 'concede';

const SN = ['左边', '右边'];
const ZH = ['零', '一', '两', '三', '四', '五', '六', '七', '八', '九'];
const HAND_COOLDOWN = 45000;
const HAND_CHANCE = 0.25;
const DAMAGE_GAP = 20000;

const zh = (n: number): string => {
  n = Math.max(0, Math.trunc(n));
  if (n < 10) return ZH[n];
  const digit = (x: number) => x === 2 ? '二' : ZH[x];
  if (n < 20) return '十' + (n % 10 ? digit(n % 10) : '');
  return n < 100 ? digit(Math.floor(n / 10)) + '十' + (n % 10 ? digit(n % 10) : '') : String(n);
};

const cap = (s: string): string => s.length <= 64 ? s : s.slice(0, 63) + '。';

const cleanName = (name: string | undefined, max = 20): string => {
  const t = (name ?? '').replace(/\s+/g, ' ').trim();
  return t.length <= max ? t : t.slice(0, max - 1) + '…';
};

const masterName = (raw?: string): string => {
  const n = cleanName(raw, 10);
  if (!n) return '主宰';
  return n.includes('主宰') ? n : '主宰' + n;
};

const totalOf = (s: Side): number => s.front + s.back;

const rowSplitSide = (a: Side, b: Side): number => {
  if (a.front > b.front && b.back > a.back) return 0;
  if (b.front > a.front && a.back > b.back) return 1;
  return -1;
};

const activeContrastSide = (a: Side, b: Side): number => {
  if (totalOf(a) > totalOf(b) && a.ready < b.ready) return 0;
  if (totalOf(b) > totalOf(a) && b.ready < a.ready) return 1;
  return -1;
};

const fewerStrongerSide = (a: Side, b: Side): number => {
  if (totalOf(a) < totalOf(b) && a.power > b.power) return 0;
  if (totalOf(b) < totalOf(a) && b.power > a.power) return 1;
  return -1;
};

const equalCountPowerSide = (a: Side, b: Side): number => {
  const ta = totalOf(a);
  const tb = totalOf(b);
  if (ta !== tb || ta === 0 || a.power === b.power) return -1;
  return a.power > b.power ? 0 : 1;
};

const emptyRowSide = (s: Side): string => {
  if (s.front === 0 && s.back > 0) return 'front';
  if (s.back === 0 && s.front > 0) return 'back';
  return '';
};

const STANDBY: Pair[] = [
  ['这里是十二军团，下一场对局稍后开始。', '您正在收看十二军团，稍后为您带来下一场对局。'],
  ['稍事休息，稍后回到十二军团的赛场。', '这里是十二军团，我们稍后继续。'],
  ['欢迎继续收看十二军团，一起期待接下来的对局。', '十二军团的比赛稍后继续，感谢您的陪伴。'],
];

const EV_PRI: Record<Kind, number> = {
  attack: 3,
  master: 3,
  block: 4,
  defeat: 4,
  tactic: 2,
  deploy: 2,
  storm: 2,
};

const EV: Record<Kind, ((s: string, n: string) => string)[]> = {
  attack: [
    (s, n) => `${s}${n}发起进攻。`,
    (s, n) => `${s}${n}攻上来了。`,
    (s, n) => `${s}${n}开始进攻。`,
  ],
  master: [
    (s, n) => `${s}的${n}向主宰发起进攻。`,
    (s, n) => `${n}从${s}攻向对方主宰。`,
    (s, n) => `这次进攻，${s}的${n}瞄准了主宰。`,
  ],
  block: [
    (s) => `${s}挡住了这次进攻。`,
    (s) => `${s}把这次进攻挡住了。`,
    (s) => `${s}成功挡住了这次进攻。`,
  ],
  defeat: [
    (_s, n) => `${n}被击破了。`,
    (_s, n) => `被击破的是${n}。`,
    (_s, n) => `${n}这一下被击破了。`,
  ],
  tactic: [
    (s, n) => n ? `${s}打出战术${n}。` : `${s}打出一张战术。`,
    (s, n) => n ? `${s}用出战术${n}。` : `${s}用出一张战术。`,
    (s, n) => n ? `${s}交出战术${n}。` : `${s}交出一张战术。`,
  ],
  deploy: [
    (s, n) => `${s}派出了${n}。`,
    (s, n) => `${n}加入了${s}的阵容。`,
    (s, n) => `再看${s}，${n}登场了。`,
  ],
  storm: [
    (_s, n) => n ? `天灾换成${n}了。` : '天灾换了。',
    (_s, n) => n ? `场上天灾变为${n}。` : '场上天灾有变化。',
    (_s, n) => n ? `现在天灾是${n}。` : '现在天灾更新了。',
  ],
};

const DMG_FIRST = (s: string, h: string): string[] => [
  `${s}的主宰还剩${h}点血量。`,
  `${s}的主宰现在还有${h}点血量。`,
  `${s}主宰受到伤害，现在还剩${h}点血量。`,
];

const DMG_LOW = (s: string, h: string): string[] => [
  `${s}主宰只剩${h}点血量了。`,
  `${s}的主宰只剩${h}点血量，局势紧张了。`,
  `${s}要小心了，主宰还剩${h}点血量。`,
];

const DMG_ORD = (s: string): string[] => [
  `${s}主宰受到了伤害。`,
  `这一下，${s}的主宰承受了伤害。`,
  `${s}主宰的血量又降了一截。`,
];

export function createNarrator(random: () => number = Math.random) {
  let prev: [Side, Side] | undefined;
  let lastPosTopic = '';
  let lastHandSig = '';
  let lastNumberAt = -Infinity;
  let firstDamageDone = false;
  let lastHitAt = [-Infinity, -Infinity];
  let lastDamageAt = -Infinity;
  let lastTpl: Record<string, number> = {};

  const r01 = (): number => {
    const r = random();
    if (!Number.isFinite(r)) return 0;
    if (r <= 0) return 0;
    if (r >= 1) return 0.999999;
    return r;
  };

  const pick = <T>(arr: T[], last: number): { value: T; index: number } => {
    const n = arr.length;
    let index = Math.floor(r01() * n);
    if (index === last && n > 1 && last >= 0 && last < n) {
      const j = Math.floor(r01() * (n - 1));
      index = j >= last ? j + 1 : j;
    }
    return { value: arr[Math.min(index, n - 1)], index };
  };

  const sayOne = (priority: number, options: string[], key: string): Out => {
    const chosen = pick(options, lastTpl[key] ?? -1);
    lastTpl[key] = chosen.index;
    return { priority, options: [cap(chosen.value)] };
  };

  const sayPair = (priority: number, pairs: Pair[], key: string): Out => {
    const chosen = pick(pairs, lastTpl[key] ?? -1);
    lastTpl[key] = chosen.index;
    const options = [chosen.value[0], chosen.value[1]];
    if (r01() < 0.5) options.reverse();
    return { priority, options: options.map(cap) };
  };

  function position(sides: Side[], now: number): Out | undefined {
    if (!Array.isArray(sides) || sides.length < 2 || !Number.isFinite(now)) return undefined;
    const cur: [Side, Side] = [{ ...sides[0] }, { ...sides[1] }];
    const old = prev;
    // Comparisons must also qualify a previously concealed formation.
    const concealed = cur.some(s => s.hidden) || old?.some(s => s.hidden);
    const h0 = cur[0].hand;
    const h1 = cur[1].hand;

    if (
      typeof h0 === 'number' &&
      typeof h1 === 'number' &&
      Number.isFinite(h0) &&
      Number.isFinite(h1) &&
      Math.abs(h0 - h1) < 3
    ) {
      lastHandSig = '';
    }

    const lineChanged = !old || cur.some((s,i) => s.front !== old[i].front || s.back !== old[i].back);
    if (old && !lineChanged && cur.every((s,i) =>
      s.ready === old[i].ready && s.power === old[i].power && s.hidden === old[i].hidden
    )) return undefined;

    const candidates: Candidate[] = [];
    const add = (topic: string, rank: number, pair: Pair): void => {
      candidates.push({ topic, rank, pair });
    };

    const addRowChange = (i: number, label: string, topic: string, delta: number): void => {
      if (delta === 0) return;
      const side = SN[i];
      const count = Math.abs(delta);
      const amount = count === 1 ? '一支' : `${zh(count)}支`;
      const pair: Pair = delta > 0
        ? [`${side}${label}多了${amount}军团。`, `${side}${label}比刚才多了${amount}军团。`]
        : [`${side}${label}少了${amount}军团。`, `${side}${label}比刚才少了${amount}军团。`];
      add(topic, 60, pair);
    };

    if (old) {
      for (let i = 0; i < 2; i++) {
        addRowChange(i, '前排', 'frontChange', cur[i].front - old[i].front);
        addRowChange(i, '后排', 'backChange', cur[i].back - old[i].back);
      }
    }

    const curKnown = !cur[0].hidden && !cur[1].hidden;

    if (curKnown) {
      for (let i = 0; i < 2; i++) {
        const nowRow = emptyRowSide(cur[i]);
        if (!nowRow) continue;
        const oldKnown = !!old && !old[0].hidden && !old[1].hidden;
        const oldRow = oldKnown && old ? emptyRowSide(old[i]) : '';
        if (nowRow === oldRow) continue;
        const side = SN[i];
        const pair: Pair = nowRow === 'front'
          ? [`${side}的军团都在后排，前排暂时空着。`, `${side}前排空着，军团集中在后排。`]
          : [`${side}的军团都集中在前排。`, `${side}后排空着，军团都在前排。`];
        add('rowEmpty', 85, pair);
      }
    }

    if (old) {
      const bothKnown = curKnown && !old[0].hidden && !old[1].hidden;
      for (let i = 0; i < 2; i++) {
        const before = old[i];
        const nowSide = cur[i];
        const side = SN[i];
        const beforeTotal = totalOf(before);
        const nowTotal = totalOf(nowSide);

        if (bothKnown && before.ready > 0 && beforeTotal > 0 && nowSide.ready === 0 && nowTotal > 0) {
          add('allRest', 95, [
            `${side}刚才还有军团活跃，现在都在休整。`,
            `${side}之前还有活跃军团，现在都在休整状态。`,
          ]);
        }
        if (bothKnown && before.ready === 0 && beforeTotal > 0 && nowSide.ready > 0) {
          add('allWake', 90, [
            `${side}刚才都在休整，现在有军团活跃了。`,
            `${side}之前都是休整状态，现在有活跃军团了。`,
          ]);
        }

        const readyDelta = nowSide.ready - before.ready;
        if (readyDelta > 0) {
          add('activeUp', 50, [
            `${side}活跃军团比刚才多了。`,
            `${side}现在活跃的军团比刚才多。`,
          ]);
        }
        if (readyDelta < 0) {
          add('activeDown', 50, [
            `${side}活跃军团比刚才少了。`,
            `${side}现在活跃的军团比刚才少。`,
          ]);
        }
      }
    }

    const splitNow = rowSplitSide(cur[0], cur[1]);
    const splitOld = old ? rowSplitSide(old[0], old[1]) : -1;
    if (splitNow >= 0 && splitNow !== splitOld) {
      const frontSide = SN[splitNow];
      const backSide = SN[1 - splitNow];
      add('rowSplit', 100, [
        `${frontSide}前排军团更多，${backSide}后排军团更多。`,
        `前排是${frontSide}的军团多，到了后排，${backSide}占了数量优势。`,
      ]);
    }

    const activeNow = activeContrastSide(cur[0], cur[1]);
    const activeOld = old ? activeContrastSide(old[0], old[1]) : -1;
    if (activeNow >= 0 && activeNow !== activeOld) {
      const manySide = SN[activeNow];
      const activeSide = SN[1 - activeNow];
      add('activeCompare', 100, [
        `${manySide}军团更多，活跃的却是${activeSide}多。`,
        `${manySide}军团数量更多，活跃的却是${activeSide}更多。`,
      ]);
    }

    const fewerNow = fewerStrongerSide(cur[0], cur[1]);
    const fewerOld = old ? fewerStrongerSide(old[0], old[1]) : -1;
    if (fewerNow >= 0 && fewerNow !== fewerOld) {
      const side = SN[fewerNow];
      add('fewerStronger', 100, [
        `${side}军团少，总兵力反倒占优。`,
        `${side}军团数量更少，总兵力反倒领先。`,
      ]);
    }

    const equalNow = equalCountPowerSide(cur[0], cur[1]);
    const equalOld = old ? equalCountPowerSide(old[0], old[1]) : -1;
    if (equalNow >= 0 && equalNow !== equalOld) {
      const side = SN[equalNow];
      add('equalPower', 85, [
        `两边的军团一样多，总兵力是${side}领先。`,
        `两边军团数量相同，总兵力${side}更高。`,
      ]);
    }

    // A mid-game cut can start on an asymmetric board with concealed cards.
    const compareCount = (a: Side, b: Side) => Math.sign(totalOf(a) - totalOf(b));
    const advantage = compareCount(cur[0], cur[1]);
    if (advantage && (!old || advantage !== compareCount(old[0], old[1]))) {
      const side = SN[advantage > 0 ? 0 : 1];
      add('numbers', 45, [
        `${side}在场上的军团更多。`,
        `看军团数量，${side}占了上风。`,
      ]);
    }

    // Prefer changes in the balance of forces over listing individual slots.
    if (old) {
      const diff = cur[0].power - cur[1].power;
      const previous = old[0].power - old[1].power;
      if (diff * previous < 0) {
        const side = SN[diff > 0 ? 0 : 1];
        add('overtake', 105, [
          `${side}刚才总兵力还落后，现在已经反超了。`,
          `场上总兵力的领先方换成了${side}。`,
        ]);
      } else if (previous && !diff && cur[0].power > 0) {
        add('level', 90, ['两边场上的总兵力已经持平了。','场上总兵力现在打平了。']);
      }
    }

    const eligible = candidates.filter(c => c.topic !== lastPosTopic);
    prev = cur;

    if (eligible.length) {
      const topRank = Math.max(...eligible.map(c => c.rank));
      const top = eligible.filter(c => c.rank === topRank);
      const chosen = top.length === 1 ? top[0] : top[Math.floor(r01() * top.length)];
      lastPosTopic = chosen.topic;
      const pair = chosen.pair;
      if (concealed) {
        const prefix = sayOne(1, ['只看明牌，','从亮出的军团来看，','看场上的明牌，'], 'scope').options[0];
        return sayPair(1, [[prefix + pair[0], prefix + pair[1]]], 'pos');
      }
      return sayPair(1, [pair], 'pos');
    }

    if (!lineChanged) return undefined;
    if (typeof h0 !== 'number' || typeof h1 !== 'number' || !Number.isFinite(h0) || !Number.isFinite(h1)) return undefined;

    const gap = Math.abs(h0 - h1);
    if (gap < 3 || lastPosTopic === 'hand' || now - lastNumberAt < HAND_COOLDOWN) return undefined;

    const lead = h0 > h1 ? 0 : 1;
    const other = 1 - lead;
    const sig = `${lead}:${gap}`;
    if (sig === lastHandSig) return undefined;
    lastHandSig = sig;
    if (r01() >= HAND_CHANCE) return undefined;

    const handPairs: Pair[] = [
      [`${SN[lead]}手牌比${SN[other]}多${zh(gap)}张。`, `${SN[other]}手牌比${SN[lead]}少${zh(gap)}张。`],
      [`手牌数上，${SN[lead]}比${SN[other]}多${zh(gap)}张。`, `${SN[lead]}的手牌比${SN[other]}多出${zh(gap)}张。`],
    ];
    lastPosTopic = 'hand';
    lastNumberAt = Math.max(lastNumberAt, now);
    return sayPair(1, handPairs, 'pos:hand');
  }

  function damage(side: number, before: number, hp: number, now: number, hasAction: boolean): Out | undefined {
    if (
      (side !== 0 && side !== 1)
      || !Number.isFinite(before)
      || !Number.isFinite(hp)
      || !Number.isFinite(now)
      || hp <= 0
      || hp >= before
    ) {
      return undefined;
    }
    if (now < lastHitAt[side]) return undefined;

    const sideName = SN[side];

    if (hasAction && hp > 3) return undefined;
    if (!firstDamageDone) {
      firstDamageDone = true;
      lastHitAt[side] = now;
      lastDamageAt = Math.max(lastDamageAt, now);
      lastNumberAt = Math.max(lastNumberAt, now);
      return sayOne(5, DMG_FIRST(sideName, zh(hp)), 'dmg:first');
    }

    if (before > 3 && hp <= 3) {
      lastHitAt[side] = now;
      lastDamageAt = Math.max(lastDamageAt, now);
      lastNumberAt = Math.max(lastNumberAt, now);
      return sayOne(5, DMG_LOW(sideName, zh(hp)), 'dmg:low');
    }

    if (hp <= 3) return undefined;
    if (now - lastDamageAt < DAMAGE_GAP) return undefined;
    if (before - hp === 1 && r01() >= 0.35) return undefined;

    lastHitAt[side] = now;
    lastDamageAt = Math.max(lastDamageAt, now);
    return sayOne(3, DMG_ORD(sideName), 'dmg:ord');
  }

  function event(kind: Kind, side: number, name?: string): Out | undefined {
    const templates = EV[kind];
    if (!templates || (kind !== 'storm' && side !== 0 && side !== 1)) return undefined;

    const clean = cleanName(name, 20);
    const fallback = kind === 'defeat'
      ? '防守军团'
      : kind === 'attack' || kind === 'master'
        ? '军团'
        : kind === 'deploy'
          ? '新军团'
          : '';
    const usedName = clean || fallback;
    const sideName = side === 0 ? SN[0] : SN[1];

    return sayOne(
      EV_PRI[kind],
      templates.map(template => template(sideName, usedName)),
      `ev:${kind}`,
    );
  }

  function scene(kind: SceneKind, side?: number, left?: string, right?: string): Out | undefined {
    if (kind === 'standby') return sayPair(1, STANDBY, 'sc:standby');

    if (kind === 'intro') {
      const l = masterName(left);
      const r = masterName(right);
      return sayOne(2, [
        `${SN[0]}${l}，${SN[1]}${r}，即将开赛。`,
        `${SN[0]}${l}对${SN[1]}${r}，马上开赛。`,
        `开赛在即，${SN[0]}${l}，${SN[1]}${r}。`,
      ], 'sc:intro');
    }

    if (kind === 'draft') {
      return sayOne(2, ['接下来是天灾禁选。', '现在进入天灾禁选。', '下面进行天灾禁选。'], 'sc:draft');
    }

    if (kind !== 'win' && kind !== 'zero' && kind !== 'concede') return undefined;

    if (side !== 0 && side !== 1) return undefined;
    const winner = side;
    const winnerSide = SN[winner];
    const loserSide = SN[1 - winner];
    let lines: string[];

    if (kind === 'win') {
      lines = [
        `对局结束，${winnerSide}拿下这一局。`,
        `比赛结束，${winnerSide}拿下这一局。`,
        `这一局打完，${winnerSide}拿下这一局。`,
      ];
    } else if (kind === 'zero') {
      lines = [
        `${loserSide}主宰血量归零，${winnerSide}拿下这一局。`,
        `${loserSide}主宰血量归零了，${winnerSide}拿下这一局。`,
        `这一下${loserSide}主宰血量归零，${winnerSide}拿下这一局。`,
      ];
    } else {
      lines = [
        `${loserSide}投降，${winnerSide}拿下这一局。`,
        `${loserSide}选择投降，${winnerSide}拿下这一局。`,
        `${loserSide}投降了，${winnerSide}拿下这一局。`,
      ];
    }

    return sayOne(6, lines, `sc:${kind}:${winner}`);
  }

  function reset(): void {
    prev = undefined;
    lastPosTopic = '';
    lastHandSig = '';
    lastNumberAt = -Infinity;
    firstDamageDone = false;
    lastHitAt = [-Infinity, -Infinity];
    lastDamageAt = -Infinity;
    lastTpl = {};
  }

  return { position, damage, event, scene, reset };
}
