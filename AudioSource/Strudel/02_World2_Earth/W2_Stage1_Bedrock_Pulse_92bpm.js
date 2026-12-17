setcps(92/60/4)
const flow = slider(520, 160, 2200)

// 1. Base Pulse: Heavy subterranean sub-saw drone (8-bar)
$: note(`<
  [d1 ~ ~ ~ d1 ~ ~ ~] [d1 ~ ~ ~ f1 ~ e1 ~]
  [c1 ~ ~ ~ c1 ~ ~ ~] [a1 ~ ~ ~ g1 ~ f1 ~]
  [d1 ~ ~ ~ d1 ~ ~ ~] [bb1 ~ ~ ~ a1 ~ g1 ~]
  [f1 ~ ~ ~ e1 ~ ~ ~] [d1 ~ ~ ~ a0 ~ ~ ~]
>`).s("sawtooth").lpf(flow).lpq(3).distort(0.3)
  .decay(0.45).sustain(0.4).gain(0.68).orbit(2)

// 2. Drive: Slow cavernous stomp kick + metallic rim echo
$: s("bd ~ ~ ~ ~ ~ bd ~").lpf(280).distort(0.2).gain(1.1)
  .duck("2").duckdepth(0.65).duckattack(0.2)
$: s("~ ~ ~ ~ rim ~ ~ ~").lpf(1900).crush(5).room(0.85).gain(0.48)

// 3. Gate / Checkpoint Layer: Deep mossy fifths pad
$: note("<[d2,a2] [d2,a2] [c2,g2] [a1,e2] [d2,a2] [bb1,f2] [f2,c3] [d2,a2]>")
  .s("triangle").lpf(flow).attack(0.35).release(1.1).room(0.75).gain(0.34).orbit(2)

// 4. Flow Overdrive: Rhythmic mechanical drive clicks
$: s("[~ rim ~ ~ ~ rim ~ hh]").bpf(2400).crush(6).delay(0.35).delaytime(0.375).gain(0.25)
