setcps(86/60/4)
const flow = slider(620, 160, 2400)

// 1. Base Pulse: Minimalist Cliff Martinez hypnotic crystalline pulse (8-bar)
$: note(`<
  [e3 b3 g4 b3 e3 b3 g4 b3] [e3 b3 f#4 b3 e3 b3 f#4 b3]
  [c3 g3 e4 g3 c3 g3 e4 g3] [c3 g3 d4 g3 c3 g3 d4 g3]
  [a2 e3 c4 e3 a2 e3 c4 e3] [a2 e3 b3 e3 a2 e3 b3 e3]
  [b2 f#3 d4 f#3 b2 f#3 d4 f#3] [b2 f#3 c4 f#3 b2 f#3 b3 f#3]
>`).s("triangle").lpf(flow).lpq(2).attack(0.015).decay(0.34).sustain(0).release(0.5)
  .delay(0.65).delaytime(0.5).delayfeedback(0.56).room(0.92).pan(sine.slow(7)).gain(0.48).orbit(2)

// 2. Deep Nocturnal Bass Swell: Muffled warm sub-saw underneath
$: note("<e1 e1 c1 c1 a0 a0 b0 b0>")
  .s("supersaw").lpf(280).attack(0.75).sustain(0.85).release(1.6).room(0.8).gain(0.46).orbit(2)

// 3. Drive: Distant nocturnal heartbeat + soft rain-washed rim
$: s("bd ~ ~ ~ ~ ~ bd ~").lpf(210).gain(0.88).duck("2").duckdepth(0.52).duckattack(0.22)
$: s("~ ~ ~ rim ~ ~ ~ ~").lpf(1600).delay(0.45).delaytime(0.375).room(0.9).gain(0.28)

// 4. Gate / Checkpoint Layer: Floating wide LA-night glass chords
$: note(`<
  [e3,g3,b3,f#4] [e3,g3,b3,d4] [c3,e3,g3,b3] [c3,e3,g3,d4]
  [a2,c3,e3,g3] [a2,c3,e3,b3] [b2,d3,f#3,a3] [b2,e3,f#3,b3]
>`).s("supersaw").lpf(flow).attack(0.85).sustain(0.8).release(1.8).room(0.94).gain(0.26).orbit(2)

// 5. Flow Overdrive: Ghostly echoing high rain chimes
$: note(`<
  [~ ~ b4 ~ ~ ~ ~ ~] [~ ~ ~ ~ g5 ~ f#5 ~]
  [~ ~ g4 ~ ~ ~ ~ ~] [~ ~ ~ ~ e5 ~ d5 ~]
  [~ ~ e4 ~ ~ ~ ~ ~] [~ ~ ~ ~ c5 ~ b4 ~]
  [~ ~ f#4 ~ ~ ~ ~ ~] [~ ~ ~ ~ b4 ~ ~ ~]
>`).s("sine").attack(0.02).decay(0.42).sustain(0).release(0.9)
  .delay(0.72).delaytime(0.5).delayfeedback(0.62).room(0.95).pan(sine.slow(5)).gain(0.34).orbit(2)
