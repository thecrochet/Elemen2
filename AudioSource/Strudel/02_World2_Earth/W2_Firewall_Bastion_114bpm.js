setcps(114/60/4)
const flow = slider(1450, 220, 4800)

// 1. Seismic Ground-Pound Bass (C Minor 16-Bar)
$: note(`<
  [c1 ~ ~ c1 ~ ~ eb1 d1] [c1 ~ ~ c1 ~ ~ g0 ~] [ab0 ~ ~ ab0 ~ ~ bb0 ~] [g0 ~ ~ g0 bb0 ~ b0 ~]
  [c1 c1 ~ c2 ~ c1 eb1 d1] [c1 c1 ~ c2 ~ bb0 g0 bb0] [ab0 ab0 ~ ab1 ~ ab0 bb0 ab0] [g0 g0 ~ g1 bb0 g0 b0 d1]
  [eb1 ~ eb1 eb2 ~ eb1 d1 c1] [bb0 ~ bb0 bb1 ~ bb0 c1 d1] [f1 ~ f1 f2 ~ f1 eb1 d1] [c1 ~ c1 c2 ~ bb0 g0 ~]
  [ab0 ab1]*8 [bb0 bb1]*8 [c1 c2]*8 [g0 g1 ab0 ab1 b0 b1 d1 g1]*2
>`).s("supersaw").lpf(flow).lpq(5).distort(0.6)
  .decay(0.18).sustain(0.32).gain(0.74).orbit(2)

// 2. Drive: Ground-Pound Stomp Kick + Heavy Security Snare/Anvil
$: s(`<
  [bd ~ ~ ~ ~ ~ bd ~] [bd ~ ~ ~ ~ ~ bd ~] [bd ~ ~ bd ~ ~ ~ ~] [bd ~ bd ~ bd*2 ~ ~ ~]
  [bd ~ ~ bd bd ~ ~ ~] [bd ~ ~ bd bd ~ bd ~] [bd ~ ~ bd bd ~ ~ ~] [bd ~ bd ~ bd*2 bd*2]
  [bd*4] [bd*4] [bd*4] [bd ~ ~ bd bd ~ bd ~]
  [bd*4] [bd*4] [bd*4] [bd bd bd*2 bd*4]
>`).distort(0.34).gain(1.18).duck("2").duckdepth(0.84).duckattack(0.14)

$: s(`<
  [~ ~ ~ rim] [~ ~ ~ rim] [~ ~ [sd,cp] ~] [~ [sd,cp] rim*2 [sd,cp]]
  [~ [sd,cp,rim] ~ [sd,cp]] [~ [sd,cp,rim] ~ [sd,cp]] [~ [sd,cp,rim] ~ [sd,cp]] [~ [sd,cp] sd*2 [sd,cp]*2]
  [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]]
  [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [sd*4 [sd,cp]*4]
>`).lpf(3400).distort(0.22).room(0.55).gain(0.88)

// 3. Defender Firewall Brass Chords (Monumental architectural swells)
$: note(`<
  [c2,g2,eb3] [c2,g2,d3] [ab1,eb2,c3] [g1,d2,b2]
  [c2,g2,eb3] [bb1,f2,d3] [ab1,eb2,c3] [g1,d2,b2]
  [eb2,bb2,g3,bb3] [bb1,f2,d3,f3] [f2,c3,ab3,c4] [c2,g2,eb3,g3]
  [ab1,eb2,c3,eb3] [bb1,f2,d3,f3] [c2,g2,eb3,g3] [g1,d2,b2,g3]
>`).s("supersaw").lpf(flow).lpq(2.5).distort(0.28)
  .attack(0.18).sustain(0.82).release(0.75).room(0.65).gain(0.36).orbit(2)

// 4. Sweeping Security Laser Grid (High resonant sweeping saw cuts across the room!)
$: note(`<
  [~] [~] [c5 ~ ~ ~] [b4 ~ ~ ~]
  [c5 ~ eb5 d5 ~ c5 g4 ~] [bb4 ~ d5 c5 ~ bb4 f4 ~] [ab4 ~ c5 bb4 ~ ab4 eb4 ~] [g4 ~ b4 d5 ~ g5 ~ ~]
  [g5 ~ ~ eb5 ~ bb4 ~ g4] [f5 ~ ~ d5 ~ bb4 ~ ~] [ab5 ~ ~ f5 ~ c5 ~ f5] [g5 ~ ~ eb5 ~ c5 ~ ~]
  [c5 eb5 g5 c6]*2 [d5 f5 bb5 d6]*2 [eb5 g5 c6 eb6]*2 [d5 b4 g4 d4 b4 d5 g5 b5]
>`).s("sawtooth").lpf(sine.range(700, 4800).slow(4)).lpq(7.5).distort(0.3)
  .decay(0.22).sustain(0.12).delay(0.35).delaytime(0.375).pan(sine.slow(3)).gain(0.38).orbit(2)

// 5. Flow Overdrive: Precision Ratchet & Laser-Tick Hats
$: s("[hh hh rim hh]*4").hpf(3600).crush(6).gain(0.25)
