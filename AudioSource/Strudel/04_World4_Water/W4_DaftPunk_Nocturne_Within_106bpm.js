setcps(106/60/4)
const flow = slider(940, 200, 3400)

// 1. Base Pulse: Silky 'Something About Us' soulful pulsing bassline (8-bar)
$: note(`<
  [c1 ~ c1 ~ c2 ~ b0 ~] [b0 ~ b0 ~ b1 ~ g0 ~]
  [a0 ~ a0 ~ a1 ~ g0 ~] [e1 ~ e1 ~ d1 ~ b0 ~]
  [c1 ~ c1 ~ e1 ~ g1 ~] [d1 ~ d1 ~ f#1 ~ a1 ~]
  [b0 ~ b0 ~ d1 ~ f#1 ~] [e1 ~ e1 ~ g1 ~ e1 ~]
>`).s("sawtooth").lpf(flow).lpq(2.2).decay(0.28).sustain(0.42).room(0.48).gain(0.64).orbit(2)

// 2. Drive: Tight warm RAM-style pocket kick + crisp muffled rim/snare
$: s("bd ~ ~ bd bd ~ ~ ~").lpf(300).gain(0.98).duck("2").duckdepth(0.65).duckattack(0.18)
$: s("~ [sd,rim] ~ [sd,rim]").lpf(2200).room(0.78).gain(0.56)

// 3. Lush Minor-9th Electric-Piano Chords (Something About Us / Within warmth)
$: note(`<
  [c3,e3,g3,b3,d4] [b2,d3,f#3,a3,d4] [a2,c3,e3,g3,b3] [e2,b2,g3,b3,f#4]
  [c3,e3,g3,b3,d4] [d3,f#3,a3,c4,e4] [b2,d#3,f#3,a3,b3] [e2,b2,g3,b3,d4]
>`).s("triangle").lpf(flow).lpq(1.5).attack(0.12).decay(0.8).sustain(0.68).release(1.4)
  .room(0.88).gain(0.38).orbit(2)

// 4. Gate / Checkpoint Layer: Aching 'Something About Us' soulful synth lead
$: note(`<
  [~ ~ g4 ~ f#4 ~ e4 ~] [f#4 ~ ~ ~ d4 ~ ~ ~]
  [~ ~ e4 ~ d4 ~ c4 ~] [b3 ~ ~ ~ ~ ~ ~ ~]
  [~ ~ g4 ~ a4 ~ b4 ~] [a4 ~ ~ g4 f#4 ~ ~ ~]
  [~ ~ f#4 ~ g4 ~ a4 ~] [g4 ~ ~ ~ e4 ~ ~ ~]
>`).s("supersaw").lpf(flow).lpq(2.8).attack(0.05).decay(0.5).sustain(0.28).release(0.85)
  .delay(0.58).delaytime(0.375).delayfeedback(0.5).room(0.88).pan(sine.slow(6)).gain(0.38).orbit(2)

// 5. Flow Overdrive: Delicate 'Solar Sailer' glass pulse + soft misty hats
$: note("<[g5 ~ d5 ~ b4 ~ g5 ~] [f#5 ~ d5 ~ b4 ~ f#5 ~] [e5 ~ c5 ~ a4 ~ e5 ~] [g5 ~ e5 ~ b4 ~ g5 ~]>")
  .s("sine").decay(0.22).sustain(0).delay(0.6).delaytime(0.375).room(0.9).pan(sine.slow(5)).gain(0.26).orbit(2)
$: s("[~ hh hh ~]*4").hpf(4200).room(0.65).gain(0.16)
