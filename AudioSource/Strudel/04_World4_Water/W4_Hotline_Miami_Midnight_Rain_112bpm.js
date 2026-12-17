setcps(112/60/4)
const flow = slider(1150, 220, 3800)

// 1. Base Pulse: Sleazy hypnotic submerged 80s bass groove (8-bar)
$: note(`<
  [e1 ~ e2 e1 ~ g1 f#1 e1] [e1 ~ e2 e1 ~ d1 b0 d1]
  [c1 ~ c2 c1 ~ e1 d1 c1] [c1 ~ c2 c1 ~ b0 g0 b0]
  [a0 ~ a1 a0 ~ c1 b0 a0] [a0 ~ a1 a0 ~ g0 e0 g0]
  [b0 ~ b1 b0 ~ d1 c1 b0] [b0 ~ b1 b0 f#1 e1 d1 b0]
>`).s("supersaw").lpf(flow).lpq(4).distort(0.28)
  .decay(0.22).sustain(0.34).room(0.45).gain(0.66).orbit(2)

// 2. Drive: Deep hypnotic club kick + huge rain-washed 80s gated snare
$: s("bd*4").lpf(340).gain(1.02).duck("2").duckdepth(0.76).duckattack(0.16)
$: s("~ [sd,cp] ~ [sd,cp]").lpf(2200).room(0.84).gain(0.68)

// 3. Gate / Checkpoint Layer: Pulsing submerged VHS synth chords
$: note(`<
  [e3,g3,b3,d4] [e3,g3,b3,d4] [c3,e3,g3,b3] [c3,e3,g3,b3]
  [a2,c3,e3,g3] [a2,c3,e3,g3] [b2,d#3,f#3,b3] [b2,d#3,f#3,a3]
>`).struct("x ~ x ~ ~ x ~ x")
  .s("supersaw").lpf(flow).lpq(2.5).attack(0.03).decay(0.28).sustain(0.18).release(0.45)
  .room(0.82).gain(0.34).orbit(2)

// 4. Haunting Neon-Rain Earworm Hook (bouncing L/R in stereo echo)
$: note(`<
  [b4 ~ e5 ~ d5 ~ b4 ~] [g4 ~ ~ b4 ~ a4 ~ g4]
  [g4 ~ c5 ~ b4 ~ g4 ~] [e4 ~ ~ g4 ~ f#4 ~ e4]
  [e4 ~ a4 ~ g4 ~ e4 ~] [c4 ~ ~ e4 ~ d4 ~ c4]
  [f#4 ~ b4 ~ a4 ~ f#4 ~] [b4 ~ ~ ~ ~ ~ ~ ~]
>`).s("triangle").lpf(flow).lpq(3.5).attack(0.015).decay(0.32).sustain(0.08).release(0.45)
  .delay(0.62).delaytime(0.375).delayfeedback(0.55).room(0.88).pan(sine.slow(5)).gain(0.44).orbit(2)

// 5. Flow Overdrive: Sleazy submerged offbeat hi-hats
$: s("[~ hh hh oh]*4").lpf(5400).hpf(2600).room(0.6).gain(0.22)
