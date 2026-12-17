setcps(88/60/4)
const flow = slider(460, 150, 1900)

// 1. Base Pad: Submerged warm chords (8-bar)
$: note(`<
  [e2,b2,g3,d4] [e2,b2,g3,d4] [c2,g2,e3,b3] [c2,g2,e3,b3]
  [a1,e2,c3,g3] [a1,e2,c3,g3] [b1,f#2,d3,a3] [b1,f#2,d3,a3]
>`).s("supersaw").lpf(flow).lpq(1.5)
  .attack(0.8).sustain(0.85).release(1.8).room(0.92).gain(0.28).orbit(2)

// 2. Deep Sub Floor
$: note("<e1 e1 c1 c1 a1 a1 b1 b1>")
  .s("sine").attack(0.4).release(1.2).gain(0.46).orbit(2)

// 3. Gate / Checkpoint Layer: Submerged faint heartbeat
$: s("bd ~ ~ ~ ~ ~ ~ ~").lpf(190).gain(0.72)
  .duck("2").duckdepth(0.42).duckattack(0.24)

// 4. Flow Overdrive: Echoing ice-water droplets
$: note(`<
  [~ ~ b4 ~ ~ ~ ~ ~] [~ ~ ~ ~ e5 ~ d5 ~]
  [~ ~ g4 ~ ~ ~ ~ ~] [~ ~ ~ ~ b4 ~ g4 ~]
  [~ ~ e4 ~ ~ ~ ~ ~] [~ ~ ~ ~ a4 ~ g4 ~]
  [~ ~ f#4 ~ ~ ~ ~ ~] [~ ~ ~ ~ b4 ~ ~ ~]
>`).s("sine").attack(0.015).decay(0.32).sustain(0).release(0.9)
  .delay(0.72).delaytime(0.5).delayfeedback(0.62).room(0.95)
  .pan(sine.slow(6)).gain(0.36).orbit(2)
