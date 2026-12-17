setcps(98/60/4)
const flow = slider(650, 180, 2400)

// 1. Base Pulse: Submerged hypnotic 8th-note bass
$: note("<e1*8 c1*8 a1*8 g1*8>")
  .s("supersaw").lpf(flow).lpq(2).decay(0.25).sustain(0.4)
  .room(0.5).gain(0.6).orbit(2)

// 2. Drive: Deep muffled heartbeat kick + distant washed snare
$: s("bd*4").lpf(260).gain(0.95).duck("2").duckdepth(0.65).duckattack(0.2)
$: s("~ sd ~ sd").lpf(1400).room(0.9).gain(0.42)

// 3. Gate / Checkpoint Layer: Lush submerged chords
$: note("<[e3,g3,b3,d4] [c3,e3,g3,b3] [a2,c3,e3,g3] [g2,b2,d3,g3]>")
  .s("supersaw").lpf(flow).attack(0.4).release(1.2)
  .room(0.85).gain(0.32).orbit(2)

// 4. Flow Overdrive: Echoing glassy droplet chimes
$: note(`<
  [b4 ~ e5 ~ ~ g5 ~ d5]
  [g4 ~ b4 ~ ~ e5 ~ b4]
  [e4 ~ a4 ~ ~ c5 ~ g4]
  [d4 ~ g4 ~ ~ b4 ~ a4]
>`).s("sine").attack(0.01).decay(0.25).sustain(0)
  .delay(0.7).delaytime(0.45).delayfeedback(0.6).room(0.9)
  .pan(sine.slow(5)).gain(0.38).orbit(2)
