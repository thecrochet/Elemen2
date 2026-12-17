setcps(110/60/4)
const flow = slider(1050, 220, 3600)

// 1. Base Pulse: Deep rolling nocturnal bass (8-bar)
$: note(`<
  [e1 e2 e1 e1 e2 e1 d1 e1] [e1 e2 e1 e1 g1 e1 d1 b0]
  [c1 c2 c1 c1 c2 c1 b0 c1] [c1 c2 c1 c1 e1 c1 b0 g0]
  [a1 a2 a1 a1 a2 a1 g1 a1] [a1 a2 a1 a1 c2 a1 g1 e1]
  [b1 b2 b1 b1 a1 b1 g1 f#1] [b1 ~ b1 b2 a1 g1 f#1 d1]
>`).s("supersaw").lpf(flow).lpq(3.5).distort(0.18)
  .decay(0.22).sustain(0.35).room(0.45).gain(0.64).orbit(2)

// 2. Drive: Deep club heartbeat + cavernous washed snare
$: s("bd*4").lpf(320).gain(1.0).duck("2").duckdepth(0.72).duckattack(0.16)
$: s("~ [sd,rim] ~ sd").lpf(1900).room(0.85).gain(0.56)

// 3. Inverted Gravity Arp: Descending glassy ripples
$: note(`<
  [e5 b4 g4 e4]*2 [d5 b4 g4 d4]*2
  [e5 c5 g4 e4]*2 [b4 g4 e4 c4]*2
  [c5 a4 e4 c4]*2 [g4 e4 c4 a3]*2
  [d5 b4 f#4 d4]*2 [b4 f#4 d4 b3]*2
>`).s("triangle").lpf(flow).decay(0.22).sustain(0)
  .delay(0.6).delaytime(0.375).delayfeedback(0.55).room(0.85)
  .pan(sine.slow(4)).gain(0.36).orbit(2)

// 4. Gate / Checkpoint Layer: Nocturnal echoing synth melody
$: note(`<
  [b4 ~ ~ g4 ~ e4 ~ ~] [~ ~ d5 ~ b4 ~ g4 ~]
  [g4 ~ ~ e4 ~ c4 ~ ~] [~ ~ b4 ~ g4 ~ e4 ~]
  [e4 ~ ~ a4 ~ c5 ~ ~] [~ ~ b4 ~ a4 ~ g4 ~]
  [f#4 ~ ~ b4 ~ d5 ~ ~] [~ ~ ~ ~ ~ ~ ~ ~]
>`).s("supersaw").lpf(flow).attack(0.08).decay(0.5).sustain(0.25).release(0.8)
  .delay(0.55).delaytime(0.5).room(0.88).gain(0.34).orbit(2)

// 5. Flow Overdrive: Submerged misty hats
$: s("[~ hh hh hh]*4").lpf(5200).hpf(2400).room(0.7).gain(0.18)
