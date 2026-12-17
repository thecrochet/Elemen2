setcps(136/60/4)
const flow = slider(2300, 360, 7200)

// 1. Broken-Beat Slap-Voltage Bass (E Minor / Dorian — staccato funk-electro breaks + blackout drops)
$: note(`<
  [e1 ~ e2 ~ ~ e1 g1 ~ e1 ~ ~ b1 ~ d2 ~ ~]
  [e1 ~ e2 ~ ~ g1 f#1 ~ d1 ~ ~ e1 ~ ~ ~ ~]
  [c1 ~ c2 ~ ~ c1 e1 ~ g1 ~ ~ d1 ~ c1 ~ ~]
  [b0 ~ b1 ~ ~ b0 d1 ~ f#1 ~ a1 ~ b1 ~ ~ ~]
  [e1 e2 ~ ~ g1 ~ e1 ~ b1 ~ a1 g1 ~ e1 d1 ~]
  [c1 c2 ~ ~ e1 ~ c1 ~ g1 ~ f#1 e1 ~ d1 c1 ~]
  [a0 a1 ~ ~ c1 ~ a0 ~ e1 ~ d1 c1 ~ b0 a0 ~]
  [b0 ~ b1 ~ d1 ~ f#1 ~ ~ ~ ~ ~ b1*4]
  [~ ~ e1 ~ e2 ~ ~ g1 ~ e1 ~ b1 ~ d2 ~ ~]
  [~ ~ c1 ~ c2 ~ ~ e1 ~ c1 ~ g1 ~ b1 ~ ~]
  [a0 ~ a1 ~ c1 ~ d1 ~ e1 ~ g1 ~ a1 ~ b1 ~]
  [b0*2 ~ b1*2 ~ d1*2 ~ f#1*2 ~]
  [e1 ~ e2 g1 ~ e1 b1 ~ e1 ~ g1 a1 ~ b1 d2 ~]
  [c1 ~ c2 e1 ~ c1 g1 ~ d1 ~ f#1 a1 ~ d2 c2 ~]
  [g1 ~ g2 b1 ~ g1 d2 ~ a1 ~ c2 e2 ~ g2 f#2 ~]
  [b0 b1 ~ d1 d2 ~ f#1 f#2 ~ ~ ~ ~ b0*4]
>`).s("sawtooth").lpf(flow).lpq(7.2).distort(0.58)
  .decay(0.085).sustain(0.06).gain(0.74).orbit(2)

// 2. Syncopated Electro-Breakbeat Kick (Zero 4-on-floor! Features blackout drops on bars 8 & 16)
$: s(`<
  [bd ~ ~ bd ~ ~ ~ ~ bd ~ bd ~ ~ ~ ~ ~]
  [bd ~ ~ bd ~ ~ bd ~ ~ ~ bd ~ ~ ~ ~ ~]
  [bd ~ ~ bd ~ ~ ~ ~ bd ~ bd ~ ~ bd ~ ~]
  [bd ~ ~ ~ bd ~ bd ~ ~ ~ bd*2 ~ ~ ~ ~ ~]
  [bd ~ ~ bd ~ ~ bd ~ bd ~ ~ bd ~ ~ bd ~]
  [bd ~ ~ bd ~ ~ bd ~ bd ~ bd ~ ~ bd ~ ~]
  [bd ~ ~ bd ~ ~ ~ bd bd ~ ~ bd ~ bd ~ ~]
  [bd ~ bd ~ ~ ~ bd ~ ~ ~ ~ ~ bd*2 bd*2]
  [~ ~ bd ~ ~ bd ~ ~ bd ~ ~ bd ~ ~ ~ ~]
  [~ ~ bd ~ ~ bd ~ ~ bd ~ bd ~ ~ bd ~ ~]
  [bd ~ ~ bd ~ bd ~ ~ bd ~ bd ~ bd ~ ~ ~]
  [bd*2 ~ bd*2 ~ bd*2 ~ bd*2 ~]
  [bd ~ ~ bd ~ ~ bd ~ bd ~ ~ bd ~ ~ bd ~]
  [bd ~ ~ bd ~ bd ~ ~ bd ~ ~ bd ~ bd ~ ~]
  [bd ~ bd ~ ~ bd ~ bd ~ bd ~ ~ bd ~ bd ~]
  [bd ~ bd*2 ~ bd ~ bd*2 ~ ~ ~ ~ ~ bd*4]
>`).distort(0.3).gain(1.16).duck("2").duckdepth(0.84).duckattack(0.085)

// 3. Crisp Ghost-Snare, Electric Rim Rolls & Power-Cut Claps
$: s(`<
  [~ ~ ~ ~ [sd,cp] ~ ~ rim ~ ~ ~ ~ [sd,cp] ~ rim*2 ~]
  [~ ~ ~ ~ [sd,cp] ~ rim ~ ~ ~ ~ ~ [sd,cp] ~ ~ ~]
  [~ ~ ~ ~ [sd,cp] ~ ~ rim ~ ~ ~ ~ [sd,cp] ~ rim ~]
  [~ ~ ~ ~ [sd,cp] ~ ~ ~ ~ rim*2 ~ ~ [sd,cp] rim*2 [sd,cp] ~]
  [~ ~ ~ ~ [sd,cp] ~ ~ sd ~ ~ ~ ~ [sd,cp] ~ rim*2 ~]
  [~ ~ ~ ~ [sd,cp] ~ rim ~ ~ ~ sd ~ [sd,cp] ~ ~ rim]
  [~ ~ ~ ~ [sd,cp] ~ ~ sd ~ ~ ~ ~ [sd,cp] ~ rim*3 ~]
  [~ ~ ~ ~ [sd,cp] ~ ~ ~ ~ ~ ~ ~ sd*4]
  [~ ~ rim ~ [sd,cp] ~ ~ ~ ~ ~ rim*2 ~ [sd,cp] ~ ~ ~]
  [~ ~ rim ~ [sd,cp] ~ ~ rim ~ ~ ~ ~ [sd,cp] ~ rim*2 ~]
  [~ ~ ~ ~ [sd,cp] ~ rim ~ ~ ~ rim ~ [sd,cp] ~ sd*2 ~]
  [~ [sd,cp] ~ [sd,cp] ~ [sd,cp] sd*2 [sd,cp]*2]
  [~ ~ ~ ~ [sd,cp] ~ ~ sd ~ ~ ~ ~ [sd,cp] ~ rim*2 ~]
  [~ ~ ~ ~ [sd,cp] ~ rim ~ ~ ~ sd ~ [sd,cp] ~ sd ~]
  [~ ~ rim ~ [sd,cp] ~ ~ sd ~ ~ rim ~ [sd,cp] ~ rim*2 ~]
  [~ ~ ~ ~ [sd,cp] ~ ~ ~ ~ ~ ~ ~ [sd,cp]*4]
>`).crush(6).room(0.32).gain(0.86)

// 4. Polyrhythmic 3-Step / 5-Step Tesla Coil Arcs (Jumps across the stereo field!)
$: note(`<
  [e4 b4 g5 e4 b4 g5 e4 b4 g5 e4 b4 g5]
  [d4 a4 f#5 d4 a4 f#5 d4 a4 f#5 d4 a4 f#5]
  [c4 g4 e5 c4 g4 e5 c4 g4 e5 c4 g4 e5]
  [b3 f#4 d#5 b3 f#4 d#5 ~ ~ ~ b4 f#5 d#5]
  [e5 b4 g4 e5 b4 g4 e5 c5 a4 e5 b4 g4]
  [c5 g4 e4 c5 g4 e4 d5 a4 f#4 d5 a4 f#4]
  [a4 e4 c4 a4 e4 c4 b4 f#4 d4 b4 f#4 d4]
  [b4 d#5 f#5 b5 ~ ~ ~ ~ b5 f#5 d#5 b4]
  [g5 ~ e5 ~ b4 ~ g5 ~ e5 ~ b4 ~]
  [e5 ~ c5 ~ g4 ~ e5 ~ c5 ~ g4 ~]
  [a5 ~ e5 ~ c5 ~ b5 ~ f#5 ~ d5 ~]
  [f#5 d#5 b4 f#5 d#5 b4 b5 f#5 d#5 b5 f#5 d#5]
  [e5 g5 b5 e6 b5 g5 e5 g5 b5 e6 d6 b5]
  [c5 e5 g5 c6 g5 e5 d5 f#5 a5 d6 a5 f#5]
  [g5 b5 d6 g6 d6 b5 a5 c6 e6 a6 e6 c6]
  [b5 f#5 d#5 b4 ~ ~ ~ ~ b5 d#6 f#6 b6]
>`).s("triangle").lpf(flow).lpq(6).crush(6).decay(0.08).sustain(0)
  .delay(0.36).delaytime(0.1875).delayfeedback(0.45).pan(sine.slow(1.5)).gain(0.42).orbit(2)

// 5. Razor Voltage-Zap Stabs (Call-and-response punctuations in the empty gaps!)
$: note(`<
  [~ ~ ~ ~ ~ ~ [e4,g4,b4,f#5] ~]
  [~ ~ [d4,f#4,a4] ~ ~ ~ ~ ~]
  [~ ~ ~ ~ ~ ~ [c4,e4,g4,b4] ~]
  [~ ~ [b3,d#4,f#4] ~ ~ ~ [b3,d#4,f#4] ~]
  [[e4,g4,b4] ~ ~ [g4,b4,d5] ~ ~ [e4,g4,b4] ~]
  [[c4,e4,g4] ~ ~ [d4,f#4,a4] ~ ~ ~ ~]
  [[a3,c4,e4] ~ ~ [b3,d4,f#4] ~ ~ [c4,e4,g4] ~]
  [[b3,d#4,f#4,b4] ~ ~ ~ ~ ~ ~ ~]
  [~] [~] [~] [~ ~ [b3,d#4,f#4] [b3,d#4,f#4]]
  [[e4,g4,b4,e5] ~ ~ [d4,f#4,a4,d5] ~ ~ [e4,g4,b4] ~]
  [[c4,e4,g4,c5] ~ ~ [d4,f#4,a4,d5] ~ ~ ~ ~]
  [[g4,b4,d5] ~ ~ [a4,c5,e5] ~ ~ [b4,d5,f#5] ~]
  [[b4,d#5,f#5,b5] ~ ~ ~ ~ ~ ~ ~]
>`).s("supersaw").lpf(flow).lpq(5.5).distort(0.42).crush(7)
  .decay(0.14).sustain(0.03).room(0.42).gain(0.42).orbit(2)

// 6. High-Voltage Crackle Hats (Syncopated open-hat sizzles)
$: s("[hh oh hh rim hh hh oh hh]*2").hpf(5400).crush(5).gain(0.24)
