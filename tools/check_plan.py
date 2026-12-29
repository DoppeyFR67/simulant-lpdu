# Would a party at full HP live through every raidwide with the mits of the plan? Reads TopHealing.cs, so it checks what is really built in.
import os, re
here = os.path.dirname(os.path.abspath(__file__))
src = open(os.path.join(here, '..', 'Simulant', 'Content', 'U6b', 'Mechanics', 'TopHealing.cs'), encoding='utf-8').read()
HP = {'melee': 81729, 'healer': 74713, 'tank': 116338}
MD = {'melee': 1.0, 'healer': 0.93, 'tank': 0.61}
SCALE = 32
# seconds, magic cut, shield potency (None = no shield), needs the healer
SKILL = {'Reprisal': (10, .10, 0), 'Feint': (10, .05, 0), 'Addle': (10, .10, 0), 'Dismantle': (10, .10, 0), 'Magick Barrier': (10, .10, 0),
         'Passage of Arms': (6, .15, 0), 'Temperance': (22, .10, 0), 'Sacred Soil': (17, .10, 0), 'Expedient': (20, .10, 0), 'Fey Illumination': (20, .05, 0),
         'Consolation': (30, 0, 250), 'Crit Spreadlo': (30, 0, 837), 'Succor': (30, 0, 320)}
RECAST = {'Reprisal': 60, 'Feint': 90, 'Addle': 90, 'Dismantle': 120, 'Magick Barrier': 120, 'Passage of Arms': 120, 'Temperance': 120, 'Sacred Soil': 30,
          'Expedient': 120, 'Fey Illumination': 120, 'Consolation': 5, 'Crit Spreadlo': 60, 'Succor': 0, 'Party': 90, 'Liturgy of the Bell': 180, 'Asylum': 90,
          'Short R1': 10, 'Short R2': 10}
table = {m[1]: {int(a): (n, int(d), int(s or 0)) for a, n, d, s in re.findall(r'\[(\d+)\] = Magic\("([^"]+)", (\d+)(?:, shared: (\d+))?\)', m[2])}
         for m in re.finditer(r'AttackDamage> (P\d) = new.*?\n        \{(.*?)\n        \};', src, re.S)}


def plan(phase):
    body = re.search(r'Press\[\] Plan' + phase + r' =(.*?);\n', src, re.S)[1]
    out, offset = [], 0.0
    for m in re.finditer(r'Shift\((-?[\d.]+),|new Press\(([\d.]+), "(\w+)", ([^)]*)\)', body):
        if m[1]: offset = float(m[1]); continue
        skills = re.findall(r'"([^"]+)"', m[4])
        for i, k in enumerate(skills): out.append((float(m[2]) + offset - 2.5 + i * .6 - (len(skills) - 1) * .6, m[3], k))
    return sorted(out)


HITS = {'P1': [(80.7, 31503), (86.7, 31503), (92.7, 31503), (98.7, 31503)], 'P2': [(109.8, 31538), (109.9, 31529), (119.9, 31524)],
        'P3': [(8.9, 31573), (32, 31575), (34.5, 31587), (53, 31575), (55.5, 31587), (74, 31575), (76.5, 31587), (95.4, 31575), (101, 31587), (117.7, 31588), (139, 31597),
               (166.5, 31614), (171.5, 31615), (176.7, 31614), (181.3, 31615), (186.9, 31614), (191.7, 31615), (206.5, 31612)],
        'P5': [(41, 31624), (62.2, 31587), (75, 31529), (88, 31625), (122.7, 32788), (144.8, 31604), (157.4, 31492), (181.6, 31602), (211.7, 32789), (246.4, 31625), (262.6, 32373), (300.7, 32626)],
        'P6': [(13.3, 31649), (44.8, 31656), (81.5, 31659), (89.8, 31658), (115.4, 31659), (157.9, 31656), (182.2, 32699), (188.2, 32699), (200.2, 31668)]}
dead = late = 0
for phase in ('P1', 'P2', 'P3', 'P5', 'P6'):
    presses, ready, used = plan(phase), {}, []
    for at, who, skill in presses:
        if at < ready.get((who, skill), -99) <= at + 8: at = ready[(who, skill)]
        if ready.get((who, skill), -99) > at + .01:
            late += 1; print(f'  {phase}: {who} {skill} at {at:.0f}s still on cooldown until {ready[(who, skill)]:.0f}s'); continue
        ready[(who, skill)] = at + RECAST[skill]; used.append((at, who, skill))
    for at, attack in HITS[phase]:
        name, raw, _ = table[phase].get(attack, ('the Wave Cannon stack', 110500, 0))
        taken, shield, up = 1.0, 0, []
        for t, who, skill in used:
            if skill == 'Party': skill, spec = who + ' party', {'T1': (15, .10, 0), 'T2': (30, 0, -10), 'R1': (15, .10, 0)}[who]
            elif skill in SKILL: spec = SKILL[skill]
            else: continue
            if not t <= at < t + spec[0]: continue
            up.append(skill); taken *= 1 - spec[1]
            if spec[2]: shield = max(shield, spec[2] * SCALE if spec[2] > 0 else 0)
        row = []
        for role in HP:
            hit = raw * MD[role] * taken - shield
            row.append(f'{role} {max(0, hit) / HP[role]:.0%}'); dead += hit >= HP[role]
        print(f'{phase} {at:6.1f}s {name:28} {" ".join(row):42} {", ".join(up)}')
print('deaths from full HP:', dead, '| presses still on cooldown:', late)
