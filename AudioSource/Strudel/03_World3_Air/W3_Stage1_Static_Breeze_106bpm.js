setcps(106/60/4)
const flow = slider(1400, 350, 5000)

// 1. Base Harp: Sparse, weightless pentatonic plucks (8-bar)
$: note(`<
  [a3 ~ e4 ~ c4 ~ ~ ~] [~ ~ g4 ~ e4 ~ c4 ~]
  [f3 ~ c4 ~ a3 ~ ~ ~] [~ ~ e4 ~ c4 ~ a3 ~]
  [d3 ~ a3 ~ f3 ~ ~ ~] [~ ~ c4 ~ a3 ~ f3 ~]
  [e3 ~ b3 ~ g3 ~ ~ ~] [~ ~ d4 ~ b3 ~ g3 ~]
>`).s("triangle").lpf(flow).attack(0.015).decay(0.4).sustain(0).release(0.6)
  .delay(0.6).delaytime(0.375).delayfeedback(0.55).room(0.85).gain(0.54).orbit(2)

// 2. Warm Floor: Breath-soft sub notes
$: note("<a1 a1 f1 f1 d1 d1 e1 e1>")
  .s("sine").attack(0.35).release(1.1).gain(0.45).orbit(2)

// 3. Gate / Checkpoint Layer: Floating silver chords
$: note("<[a3,c4,e4,b4] [a3,c4,e4,b4] [f3,a3,c4,e4] [f3,a3,c4,e4] [d3,f3,a3,c4] [d3,f3,a3,c4] [e3,g3,b3,d4] [e3,g3,b3,d4]>")
  .s("triangle").lpf(flow).attack(0.6).sustain(0.65).release(1.4).room(0.9).gain(0.24).orbit(2)

// 4. Flow Overdrive: High wind-chime sparkles
$: note(`<
  [~ ~ ~ e5 ~ ~ ~ ~] [~ ~ g5 ~ ~ ~ ~ ~]
  [~ ~ ~ c5 ~ ~ ~ ~] [~ ~ e5 ~ ~ ~ ~ ~]
  [~ ~ ~ a4 ~ ~ ~ ~] [~ ~ c5 ~ ~ ~ ~ ~]
  [~ ~ ~ b4 ~ ~ ~ ~] [~ ~ d5 ~ ~ ~ ~ ~]
>`).s("sine").decay(0.45).sustain(0).delay(0.65).delaytime(0.5).room(0.9)
  .pan(sine.slow(4)).gain(0.3).orbit(2)
