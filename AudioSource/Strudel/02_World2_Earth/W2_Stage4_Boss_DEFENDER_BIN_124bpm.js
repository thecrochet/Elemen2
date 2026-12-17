setcps(124/60/4)
const flow = slider(1750, 300, 5200)

// 1. Evolving 16-Bar Golem Bass (Exterior Slams -> Entry -> Inside Maze Race -> Shakeout)
$: note(`<
  [d1 ~ ~ ~ ~ ~ d1 eb1] [d1 ~ ~ ~ ~ ~ eb1 c1] [d1 ~ ~ ~ d1 ~ eb1 ~] [d1 ~ eb1 d1 c1 ~ a0 ~]
  [d1 d1 d2 d1 ~ d1 eb1 d1] [d1 d1 d2 d1 ~ d1 f1 eb1] [c1 c1 c2 c1 ~ c1 eb1 c1] [a1 a1 a2 a1 g1 f1 eb1 c1]
  [d1 d2]*8 [eb1 eb2]*8 [f1 f2]*8 [g1 g2 ab1 ab2]*4
  [d1 ~ d1 d2 eb1 ~ d1 c1] [d1 ~ d1 d2 f1 ~ eb1 d1] [ab1 ~ ab1 g1 f1 ~ eb1 d1] [d1 eb1 f1 g1 ab1 g1 f1 eb1]
>`).s("supersaw").lpf(flow).lpq(6).distort(0.65)
  .decay(0.15).sustain(0.28).gain(0.72).orbit(2)

// 2. Golem Footsteps / Slam Impact Kick
$: s(`<
  [bd ~ ~ ~ ~ ~ ~ ~] [bd ~ ~ ~ ~ ~ bd ~] [bd ~ ~ ~ bd ~ ~ ~] [bd ~ bd ~ bd bd ~ ~]
  [bd ~ ~ bd bd ~ ~ ~] [bd ~ ~ bd bd ~ bd ~] [bd ~ ~ bd bd ~ ~ ~] [bd ~ bd ~ bd*2 bd*2]
  [bd*4] [bd*4] [bd*4] [bd*4]
  [bd ~ bd bd ~ ~ bd ~] [bd ~ bd bd ~ ~ bd ~] [bd*4] [bd bd bd*2 bd*4]
>`).distort(0.38).gain(1.2).duck("2").duckdepth(0.84).duckattack(0.12)

// 3. Hard-Drive Clicks & Heavy Metallic Snare Slams
$: s(`<
  [~ ~ rim*2 ~ ~ ~ rim ~] [~ ~ rim*2 ~ ~ rim*3 ~ ~] [~ ~ [sd,cp] ~ ~ ~ rim*2 ~] [~ [sd,cp] rim*2 [sd,cp]]
  [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] sd*2 [sd,cp]*2]
  [~ rim ~ [sd,cp]] [~ rim ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [sd*8]
  [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [sd*4 [sd,cp]*4]
>`).lpf(3400).distort(0.22).room(0.45).gain(0.86)

// 4. Groaning Metal Core (Low resonant sweep inside the golem)
$: note(`<
  [d2,eb2] [d2,eb2] [d2,f2] [d2,eb2]
  [~] [~] [~] [~]
  [d2,a2] [eb2,bb2] [f2,c3] [g2,ab2]
  [d2,ab2] [d2,g2] [d2,f2] [d2,eb2]
>`).s("sawtooth").lpf(sine.range(240, 2600).slow(8)).lpq(9)
  .attack(0.12).sustain(0.85).distort(0.5).room(0.6).gain(0.28).orbit(2)

// 5. Security Alarm / Maze Weak-Point Pulse
$: note(`<
  [~] [~] [~] [~ ~ d4 eb4]
  [d4 ~ ~ eb4 ~ ~ d4 ~] [d4 ~ ~ f4 ~ ~ eb4 ~] [c4 ~ ~ eb4 ~ ~ c4 ~] [a3 ~ c4 d4 eb4 f4 g4 a4]
  [d4 f4 a4 d5]*2 [eb4 g4 bb4 eb5]*2 [f4 a4 c5 f5]*2 [g4 bb4 ab4 g4 f4 eb4 d4 c4]
  [d5 ~ eb5 ~ d5 ~ a4 ~] [d5 ~ f5 ~ eb5 ~ d5 ~] [ab5 ~ g5 ~ f5 ~ eb5 ~] [d5 eb5 f5 g5 ab5 f5 eb5 d5]
>`).s("sawtooth").lpf(flow).lpq(7).distort(0.32)
  .decay(0.14).sustain(0).delay(0.3).delaytime(0.25).gain(0.34).orbit(2)

// 6. Clanking Industrial Hats
$: s(`<
  [~ rim ~ ~]*2 [~ rim ~ hh]*2 [hh ~ rim hh]*2 [hh*8]
  [~ hh]*4 [~ hh]*4 [~ hh]*4 [hh*16]
  [hh*16] [hh*16] [hh*16] [hh*16]
  [hh*8] [hh*8] [hh*16] [hh*16]
>`).hpf(3800).crush(5).gain(0.24)
