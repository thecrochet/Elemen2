setcps(122/60/4)
const flow = slider(1850, 320, 6200)

// 1. Base Pulse: Bouncy 'Voyager'-style French-touch funky octave bass (8-bar)
$: note(`<
  [f1 ~ f2 ~ f1 g1 a1 ~] [g1 ~ g2 ~ g1 f1 e1 ~]
  [a1 ~ a2 ~ a1 g1 e1 ~] [c2 ~ c3 ~ b1 a1 g1 ~]
  [f1 ~ f2 ~ f1 a1 c2 ~] [g1 ~ g2 ~ g1 b1 d2 ~]
  [e1 ~ e2 ~ e1 g1 b1 ~] [a1 ~ a2 ~ g1 e1 d1 ~]
>`).s("sawtooth").lpf(flow).lpq(3.2).distort(0.18)
  .decay(0.2).sustain(0.26).gain(0.64).orbit(2)

// 2. Drive: Crisp Discovery-era French-house groove (smooth pumping sidechain)
$: s("bd*4").lpf(460).gain(1.0).duck("2").duckdepth(0.78).duckattack(0.14)
$: s("~ [sd,cp] ~ [sd,cp]").hpf(360).room(0.62).gain(0.68)

// 3. Baroque 'Aerodynamic' / 'Veridis Quo' Cascade: Neoclassical 16th-note harp-synth arp
$: note(`<
  [a4 f4 c4 a3 a4 f4 c4 a3]*2 [b4 g4 d4 b3 b4 g4 d4 b3]*2
  [c5 a4 e4 c4 c5 a4 e4 c4]*2 [e5 c5 g4 e4 d5 b4 g4 d4]*2
  [a4 f4 c4 a3 c5 a4 f4 c4]*2 [b4 g4 d4 b3 d5 b4 g4 d4]*2
  [b4 g#4 e4 b3 e5 b4 g#4 e4]*2 [c5 a4 e4 c4 b4 g4 e4 c4]*2
>`).s("triangle").lpf(flow).lpq(3.5).attack(0.008).decay(0.18).sustain(0)
  .delay(0.45).delaytime(0.375).delayfeedback(0.44).room(0.72).pan(sine.slow(4)).gain(0.48).orbit(2)

// 4. Gate / Checkpoint Layer: Warm filtered Discovery house chords (pumping hard on Orbit 2)
$: note(`<
  [f2,a2,c3,e3] [g2,b2,d3,f3] [a2,c3,e3,g3] [c3,e3,g3,b3]
  [f2,a2,c3,e3] [g2,b2,d3,g3] [e2,g#2,b2,d3] [a2,c3,e3,b3]
>`).s("supersaw").lpf(flow).lpq(2.2).attack(0.08).sustain(0.85).release(0.6).room(0.78).gain(0.32).orbit(2)

// 5. Flow Overdrive: Sparkling Discovery disco-house hats
$: s("[hh hh oh hh]*4").hpf(5600).room(0.45).gain(0.22)
