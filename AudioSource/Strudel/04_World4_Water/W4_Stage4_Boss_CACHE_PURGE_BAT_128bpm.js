setcps(128/60/4)
const flow = slider(1550, 260, 4800)

// 1. Rising Flood Bass (Submerged -> Urgent Climb -> Glitch Purge -> Final Breach)
$: note(`<
  [e1*8] [e1*4 f1*4] [e1*8] [g1*4 f1*4]
  [e1 e2]*8 [c1 c2]*8 [a1 a2]*8 [b1 b2 c2 b2]*4
  [e1 ~ e1 e2 ~ e1 f1 ~] [f1 ~ f1 f2 ~ f1 g1 ~] [g1 ~ g1 g2 ~ g1 a1 ~] [b1*8]
  [e1 e1 e2 e1]*4 [f1 f1 f2 f1]*4 [g1 g1 g2 g1]*4 [b1 b2 a1 a2 g1 g2 f1 e2]*2
>`).s("supersaw").lpf(flow).lpq(4.5).distort(0.38)
  .decay(0.16).sustain(0.3).room(0.45).gain(0.68).orbit(2)

// 2. Submerged Urgency Kick
$: s(`<
  [bd ~ ~ ~ bd ~ ~ ~] [bd ~ ~ bd ~ ~ bd ~] [bd*4] [bd*4]
  [bd*4] [bd*4] [bd*4] [bd*4]
  [bd ~ bd ~ bd ~ ~ bd] [bd ~ ~ bd bd ~ bd ~] [bd*4] [bd bd bd*2 bd*4]
  [bd*4] [bd*4] [bd*4] [bd*4]
>`).lpf(420).distort(0.18).gain(1.06).duck("2").duckdepth(0.78).duckattack(0.12)

// 3. Washed-Out Panic Snare & Cache-Delete Ticks
$: s(`<
  [~ ~ rim ~ ~ ~ rim*2 ~] [~ ~ rim ~ ~ rim*2 ~ ~] [~ sd ~ sd] [~ sd ~ sd*2]
  [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] sd*2 [sd,cp]*2]
  [~ ~ sd ~] [~ rim*2 sd ~] [~ [sd,cp] ~ [sd,cp]] [sd*8]
  [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [sd*4 [sd,cp]*4]
>`).lpf(2800).room(0.72).gain(0.74)

// 4. Rising Coolant Wave Pad (Slowly sweeps brighter over 16 bars)
$: note(`<
  [e3,b3] [e3,c4] [e3,b3] [f3,c4]
  [e3,g3,b3] [c3,e3,g3] [a2,c3,e3] [b2,d#3,f#3]
  [e3,b3] [f3,c4] [g3,d4] [b3,f#4]
  [e3,g3,b3,e4] [f3,a3,c4,f4] [g3,b3,d4,g4] [b3,d#4,f#4,b4]
>`).s("supersaw").lpf(saw.range(300, 3600).slow(16)).lpq(4)
  .attack(0.15).sustain(0.85).room(0.85).gain(0.28).orbit(2)

// 5. Urgent Sonar & Inverted Gravity Arp
$: note(`<
  [~ ~ e5 ~ ~ ~ b4 ~] [~ ~ f5 ~ ~ ~ c5 ~] [~ ~ e5 ~ ~ ~ g5 ~] [~ ~ f5 ~ e5 ~ b4 ~]
  [e5 b4 g4 e4]*2 [c5 g4 e4 c4]*2 [a4 e4 c4 a3]*2 [b4 f#4 d#4 b3]*2
  [e5 ~ f5 ~ e5 ~ b4 ~] [f5 ~ g5 ~ f5 ~ c5 ~] [g5 ~ a5 ~ g5 ~ d5 ~] [b5 a5 g5 f#5 e5 d#5 c5 b4]
  [e5 g5 b5 e6]*2 [f5 a5 c6 f6]*2 [g5 b5 d6 g6]*2 [b5 a5 g5 f#5 e5 f#5 g5 b5]
>`).s("triangle").lpf(flow).lpq(6).decay(0.14).sustain(0)
  .delay(0.55).delaytime(0.375).delayfeedback(0.5).room(0.85)
  .pan(sine.slow(3)).gain(0.36).orbit(2)

// 6. Glitching Memory-Purge Hats
$: s(`<
  [hh*4] [hh*8] [hh*8] [hh*16]
  [hh*16] [hh*16] [hh*16] [hh*16]
  [hh*2 ~ hh*4 ~ hh*3 ~ hh*2] [hh ~ hh*3 hh*2 ~ hh*4] [hh*16] [hh*16]
  [hh*16] [hh*16] [hh*16] [hh*16]
>`).hpf(4200).crush(4).room(0.55).gain(0.22)
