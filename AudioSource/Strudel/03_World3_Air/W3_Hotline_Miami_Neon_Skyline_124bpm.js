setcps(124/60/4)
const flow = slider(1950, 360, 6000)

// 1. Base Pulse: Bouncy hypnotic 'Paris'-style 80s synth bass (8-bar)
$: note(`<
  [a1 ~ a2 a1 ~ a1 g1 a1] [a1 ~ a2 a1 ~ g1 e1 g1]
  [f1 ~ f2 f1 ~ f1 e1 f1] [f1 ~ f2 f1 ~ e1 c1 e1]
  [c2 ~ c3 c2 ~ c2 b1 c2] [c2 ~ c3 c2 ~ b1 g1 b1]
  [g1 ~ g2 g1 ~ g1 f1 g1] [e1 ~ e2 e1 ~ g1 b1 g1]
>`).s("sawtooth").lpf(flow).lpq(3.5).distort(0.2)
  .decay(0.2).sustain(0.25).gain(0.62).orbit(2)

// 2. Drive: Crisp vintage 80s drum machine kick + airy gated snare/clap
$: s("bd*4").lpf(480).gain(0.96).duck("2").duckdepth(0.72).duckattack(0.12)
$: s("~ [sd,cp] ~ [sd,cp]").hpf(350).room(0.62).gain(0.68)

// 3. Rooftop Harp Arp: Hypnotic 16th-note neon skyline cascade
$: note(`<
  [a3 c4 e4 g4 b4 g4 e4 c4]*2 [a3 c4 e4 a4 g4 e4 c4 a3]*2
  [f3 a3 c4 e4 g4 e4 c4 a3]*2 [f3 a3 c4 f4 e4 c4 a3 f3]*2
  [c4 e4 g4 b4 d5 b4 g4 e4]*2 [c4 e4 g4 c5 b4 g4 e4 c4]*2
  [g3 b3 d4 f4 a4 f4 d4 b3]*2 [e3 g3 b3 d4 g4 d4 b3 g3]*2
>`).s("triangle").lpf(flow).attack(0.008).decay(0.2).sustain(0)
  .delay(0.48).delaytime(0.375).delayfeedback(0.45).room(0.72).pan(sine.slow(4)).gain(0.46).orbit(2)

// 4. Gate / Checkpoint Layer: Nostalgic echoing Hotline rooftop lead hook
$: note(`<
  [e5 ~ ~ g5 ~ e5 ~ c5] [b4 ~ ~ ~ ~ ~ ~ ~]
  [c5 ~ ~ e5 ~ c5 ~ a4] [g4 ~ ~ ~ ~ ~ ~ ~]
  [g5 ~ ~ e5 ~ d5 ~ c5] [e5 ~ ~ g5 ~ e5 ~ ~]
  [d5 ~ ~ b4 ~ g4 ~ a4] [b4 ~ ~ ~ ~ ~ ~ ~]
>`).s("supersaw").lpf(flow).lpq(2.5).attack(0.02).decay(0.4).sustain(0.22).release(0.5)
  .delay(0.52).delaytime(0.375).delayfeedback(0.48).room(0.78).gain(0.38).orbit(2)

// 5. Flow Overdrive: Crisp sparkling 16th hats
$: s("hh*16").hpf(5800).room(0.45).gain(0.2)
