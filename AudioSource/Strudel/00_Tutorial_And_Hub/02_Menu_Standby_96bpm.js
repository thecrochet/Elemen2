setcps(96/60/4)
const flow = slider(620, 200, 2200)

// 1. Base Pulse: Warm slow Drive-style 8th bass (8-bar)
$: note(`<
  a1*8 a1*8 f1*8 f1*8
  c2*8 c2*8 g1*8 e1*8
>`).s("supersaw").lpf(flow).lpq(2.5).decay(0.24).sustain(0.35).room(0.55).gain(0.58).orbit(2)

// 2. Drive: Deep cabinet heartbeat + subtle rim pulse
$: s("bd ~ ~ ~ bd ~ ~ ~").lpf(260).gain(0.88).duck("2").duckdepth(0.55).duckattack(0.18)
$: s("~ ~ rim ~ ~ ~ ~ ~").lpf(1800).room(0.8).gain(0.24)

// 3. Title Chords: Iconic dark neon swell
$: note("<[a2,e3,b3,c4] [a2,e3,b3,c4] [f2,c3,e3,a3] [f2,c3,e3,a3] [c3,g3,b3,e4] [c3,g3,b3,e4] [g2,d3,b3] [e2,b2,g3]>")
  .s("supersaw").lpf(flow).attack(0.65).sustain(0.8).release(1.4).room(0.88).gain(0.28).orbit(2)

// 4. Shimmer: Sparse title-screen neon arp
$: note(`<
  [~ e4 ~ b4 ~ ~ ~ ~] [~ ~ c5 ~ ~ b4 ~ ~]
  [~ c4 ~ a4 ~ ~ ~ ~] [~ ~ g4 ~ ~ e4 ~ ~]
  [~ g4 ~ e5 ~ ~ ~ ~] [~ ~ d5 ~ ~ b4 ~ ~]
  [~ d4 ~ b4 ~ ~ ~ ~] [~ ~ b3 ~ ~ e4 ~ ~]
>`).s("triangle").lpf(1800).decay(0.32).sustain(0).delay(0.55).delaytime(0.375).delayfeedback(0.5).room(0.85).pan(sine.slow(5)).gain(0.34).orbit(2)
