setcps(120/60/4)
const flow = slider(1900, 340, 6200)

// 1. Base Pulse: Sleek 'Odd Look' pumping octave bass (8-bar)
$: note(`<
  [a1 a2]*8 [f1 f2]*8 [c2 c3]*8 [g1 g2]*8
  [a1 a2]*8 [f1 f2]*8 [d1 d2]*8 [e1 e2 g1 e2]*4
>`).s("sawtooth").lpf(flow).lpq(3).distort(0.24)
  .decay(0.16).sustain(0.24).gain(0.62).orbit(2)

// 2. Drive: Crisp nocturnal club kick + wide 80s synthpop snare/clap
$: s("bd*4").lpf(480).gain(0.98).duck("2").duckdepth(0.74).duckattack(0.13)
$: s("~ [sd,cp] ~ [sd,cp]").hpf(320).room(0.68).gain(0.7)

// 3. Sparkling Skyline Arp: Crisp 16th-note nocturnal shimmer
$: note(`<
  [a3 e4 c5 e4 a4 e4 c5 e4] [f3 c4 a4 c4 f4 c4 a4 c4]
  [c4 g4 e5 g4 c5 g4 e5 g4] [g3 d4 b4 d4 g4 d4 b4 d4]
  [a3 e4 c5 e4 a4 e4 c5 e4] [f3 c4 a4 c4 f4 c4 a4 c4]
  [d3 a3 f4 a3 d4 a3 f4 a3] [e3 b3 g#4 b3 e4 b3 g#4 b3]
>`).s("triangle").lpf(flow).attack(0.008).decay(0.22).sustain(0)
  .delay(0.52).delaytime(0.375).delayfeedback(0.46).room(0.76).pan(sine.slow(4)).gain(0.48).orbit(2)

// 4. Gate / Checkpoint Layer: Soaring melancholic 'Odd Look' lead hook
$: note(`<
  [e5 ~ ~ c5 ~ a4 ~ ~] [c5 ~ ~ a4 ~ f4 ~ ~]
  [g4 ~ c5 ~ e5 ~ d5 ~] [b4 ~ ~ ~ ~ ~ ~ ~]
  [e5 ~ ~ g5 ~ e5 ~ c5] [f5 ~ ~ e5 ~ c5 ~ a4]
  [d5 ~ ~ c5 ~ a4 ~ f4] [e5 ~ ~ ~ ~ ~ ~ ~]
>`).s("supersaw").lpf(flow).lpq(2.5).attack(0.025).decay(0.42).sustain(0.24).release(0.6)
  .delay(0.48).delaytime(0.375).room(0.8).gain(0.38).orbit(2)

// 5. Flow Overdrive: Airy 16th hi-hats
$: s("hh*16").hpf(5800).room(0.5).gain(0.2)
