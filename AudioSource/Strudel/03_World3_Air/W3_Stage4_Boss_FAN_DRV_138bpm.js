setcps(138/60/4)
const flow = slider(2600, 450, 7200)

// 1. Turbine Wind Arp (Accelerating 16-bar swirl)
$: note(`<
  [a3 e4 b4 e4]*2 [a3 f4 c5 f4]*2 [a3 g4 d5 g4]*2 [a3 e4 b4 e5]*2
  [a3 c4 e4 b4]*4 [f3 a3 c4 g4]*4 [d3 f3 a3 e4]*4 [e3 g3 b3 d4]*4
  [a4 e4 c4 a3]*4 [bb4 f4 d4 bb3]*4 [g4 d4 b3 g3]*4 [e4 b3 g3 e3 f3 g3 b3 d4]*2
  [a3 c4 e4 a4 c5 e5 c5 a4]*2 [f3 a3 c4 f4 a4 c5 a4 f4]*2 [g3 b3 d4 g4 b4 d5 b4 g4]*2 [e3 g3 b3 e4 g4 b4 e5 g5]*2
>`).s("triangle").lpf(flow).lpq(4).attack(0.006).decay(0.16).sustain(0)
  .delay(0.45).delaytime(0.25).delayfeedback(0.42).room(0.7).pan(sine.slow(2)).gain(0.5).orbit(2)

// 2. Headwind Bass (Smooth rush -> Driving gusts -> Gale Slam)
$: note(`<
  [a1*4] [a1*4] [a1*8] [a1*8]
  [a1 a2]*8 [f1 f2]*8 [d1 d2]*8 [e1 e2]*8
  [a1*8] [bb1*8] [g1*8] [e1*8]
  [a1 a1 a2 a1]*4 [f1 f1 f2 f1]*4 [g1 g1 g2 g1]*4 [e1 e2 g1 e2 b1 e2 g1 e2]*2
>`).s("supersaw").lpf(flow).lpq(3).distort(0.32)
  .decay(0.14).sustain(0.25).gain(0.62).orbit(2)

// 3. Turbine Kick & Wind-Shear Snares
$: s(`<
  [bd ~ ~ ~] [bd ~ bd ~] [bd*4] [bd*4]
  [bd*4] [bd*4] [bd*4] [bd*4]
  [bd ~ bd ~ bd ~ ~ bd] [bd ~ ~ bd bd ~ bd ~] [bd*4] [bd bd bd*2 bd*4]
  [bd*4] [bd*4] [bd*4] [bd*4]
>`).gain(0.98).duck("2").duckdepth(0.75).duckattack(0.1)

$: s(`<
  [~] [~] [~ rim ~ rim] [~ [rim,cp] ~ [rim,cp]]
  [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] sd*2 cp*2]
  [~ [rim,cp] ~ ~] [~ ~ [rim,cp] ~] [~ [sd,cp] ~ [sd,cp]] [sd*8]
  [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] sd*2 [sd,cp]*2]
>`).hpf(600).room(0.6).gain(0.68)

// 4. Sweeping Fan-Blade Rush (High resonant hats sweeping L/R)
$: s("hh*16").bpf(sine.range(1800, 8000).slow(4)).lpq(4)
  .pan(sine.slow(1.5)).room(0.55).gain(0.26)

// 5. High Debris Siren Lead
$: note(`<
  [~] [~] [e5 ~ ~ ~] [e5 ~ g5 ~]
  [a5 ~ ~ e5 ~ c5 ~ e5] [g5 ~ ~ e5 ~ c5 ~ ~] [f5 ~ ~ d5 ~ a4 ~ d5] [e5 ~ ~ b4 ~ g4 ~ ~]
  [a5 ~ e5 ~ bb5 ~ f5 ~] [g5 ~ d5 ~ e5 ~ b4 ~] [c6 ~ a5 ~ b5 ~ g5 ~] [e5 g5 b5 d6 e6 d6 b5 g5]
  [a5 ~ c6 ~ b5 ~ g5 ~] [a5 ~ f5 ~ e5 ~ c5 ~] [b5 ~ g5 ~ d5 ~ b4 ~] [e5 ~ g5 ~ b5 ~ e6 ~]
>`).s("sawtooth").lpf(flow).lpq(5).attack(0.015).decay(0.24).sustain(0.1)
  .delay(0.45).delaytime(0.375).room(0.8).gain(0.34).orbit(2)
