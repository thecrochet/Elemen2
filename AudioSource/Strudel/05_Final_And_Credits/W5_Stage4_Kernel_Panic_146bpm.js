setcps(146/60/4)
const flow = slider(2500, 380, 7000)

// 1. Memory-Dump Glitch Bass (Violent distorted A Phrygian -> A Minor 16-Bar)
$: note(`<
  [a1 ~ a1 a2 ~ bb1 a1 ~] [a1 ~ a1 a2 ~ g1 f1 e1] [f1 ~ f1 f2 ~ g1 f1 ~] [e1 ~ e1 f1 g1 bb1 a1 e1]
  [a1 a1 a2 a1]*4 [bb1 bb1 bb2 bb1]*4 [g1 g1 g2 g1]*4 [f1 f1 f2 f1 e1 e1 e2 e1]*2
  [c2 c2 c3 c2]*4 [g1 g1 g2 g1]*4 [f1 f1 f2 f1]*4 [e1 e1 e2 e1 g1 g1 b1 e2]*2
  [a1 a2 bb1 a2]*4 [c2 c3 bb1 c3]*4 [d2 d3 c2 d3]*4 [e1 e2 f1 f2 g1 g2 bb1 e2]*2
>`).s("supersaw").lpf(flow).lpq(6.5).distort(0.74).crush(6)
  .decay(0.1).sustain(0.24).gain(0.72).orbit(2)

// 2. Drive: Breakbeat-Electro Stomp -> Relentless Double-Time Panic
$: s(`<
  [bd ~ ~ bd ~ ~ bd ~] [bd ~ bd*2 ~ bd ~ ~ bd] [bd ~ ~ bd bd ~ bd ~] [bd*4]
  [bd*4] [bd*4] [bd*4] [bd bd bd*2 bd*4]
  [bd*4] [bd ~ bd*2 bd ~ ~ bd ~] [bd*4] [bd bd bd*2 bd*2]
  [bd*4] [bd*4] [bd*4] [bd bd bd*2 bd*4]
>`).distort(0.36).gain(1.16).duck("2").duckdepth(0.85).duckattack(0.09)

$: s(`<
  [~ [sd,cp] ~ rim*2] [~ [sd,cp] rim*2 [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [sd*8]
  [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] sd*2 [sd,cp]*2]
  [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] rim*2 [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] sd*2 [sd,cp]*2]
  [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [sd*4 [sd,cp]*4]
>`).distort(0.24).crush(6).room(0.38).gain(0.86)

// 3. Kernel-Panic Siren Sweep Pad (Sweeps nonstop across the 16-bar crash)
$: note(`<
  [a2,e3,bb3] [a2,e3,bb3] [f2,c3,a3] [e2,b2,g#3]
  [a2,e3,a3] [bb2,f3,bb3] [g2,d3,g3] [e2,b2,e3]
  [c3,g3,e4] [g2,d3,b3] [f2,c3,a3] [e2,b2,g#3]
  [a2,e3,c4] [bb2,f3,d4] [d3,a3,f4] [e3,b3,g#4]
>`).s("supersaw").lpf(saw.range(400, 4800).slow(8)).lpq(7)
  .attack(0.1).sustain(0.88).distort(0.38).room(0.6).gain(0.3).orbit(2)

// 4. Desperate Survival Lead & Memory-Dump Arps
$: note(`<
  [a4 ~ bb4 ~ e5 ~ ~ ~] [a4 ~ bb4 ~ g5 ~ f5 e5] [f5 ~ ~ c5 ~ a4 ~ ~] [e5 ~ ~ ~ ~ ~ ~ ~]
  [a4 bb4 e5 a5]*2 [bb4 d5 f5 bb5]*2 [g4 bb4 d5 g5]*2 [e5 f5 g5 e5 bb4 e5 g4 e5]
  [e5 ~ ~ g5 ~ e5 ~ c5] [d5 ~ ~ g5 ~ d5 ~ b4] [c5 ~ ~ f5 ~ e5 ~ c5] [b4 ~ ~ ~ g#4 ~ ~ ~]
  [a5 ~ c6 ~ bb5 ~ a5 ~] [bb5 ~ d6 ~ c6 ~ bb5 ~] [d6 ~ ~ a5 ~ f5 ~ d5] [e6 ~ ~ ~ b5 ~ g#5 ~]
>`).s("sawtooth").lpf(flow).lpq(6).distort(0.34).crush(7)
  .decay(0.2).sustain(0.14).delay(0.32).delaytime(0.1875).pan(sine.slow(3)).gain(0.38).orbit(2)

// 5. Shredded Bitstream Hats
$: s("hh*16").hpf(5000).crush(4).gain(0.26)
