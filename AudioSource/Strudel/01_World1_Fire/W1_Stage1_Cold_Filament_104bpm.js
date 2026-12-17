setcps(104/60/4)
const flow = slider(650, 180, 2400)

// 1. Base Pulse: Slow, moody Drive-style bass (8-bar progression)
$: note(`<
  [a1 ~ a1 ~ a1 ~ a1 ~] [a1 ~ a1 ~ a1 ~ g1 ~]
  [f1 ~ f1 ~ f1 ~ f1 ~] [f1 ~ f1 ~ e1 ~ g1 ~]
  [a1 ~ a1 ~ a1 ~ a1 ~] [c2 ~ c2 ~ c2 ~ b1 ~]
  [f1 ~ f1 ~ f1 ~ e1 ~] [d1 ~ d1 ~ e1 ~ ~ ~]
>`).s("sawtooth").lpf(flow).lpq(2).decay(0.28).sustain(0.35).gain(0.6).orbit(2)

// 2. Drive: Soft half-time heartbeat + distant rim click
$: s("bd ~ ~ ~ ~ ~ bd ~").lpf(320).gain(0.9).duck("2").duckdepth(0.55).duckattack(0.18)
$: s("~ ~ rim ~ ~ ~ rim ~").lpf(2200).room(0.75).gain(0.38)

// 3. Gate / Checkpoint Layer: Low atmospheric pad hum
$: note("<[a2,e3] [a2,e3] [f2,c3] [f2,c3] [a2,e3] [c3,g3] [f2,c3] [d2,e3]>")
  .s("triangle").lpf(flow).attack(0.35).release(0.9).room(0.8).gain(0.32).orbit(2)

// 4. Flow Overdrive: Sparse midnight sonar pings
$: note(`<
  [~ ~ e4 ~ ~ ~ ~ ~] [~ ~ ~ ~ d4 ~ c4 ~]
  [~ ~ c4 ~ ~ ~ ~ ~] [~ ~ ~ ~ b3 ~ g3 ~]
  [~ ~ e4 ~ ~ ~ ~ ~] [~ ~ g4 ~ ~ ~ e4 ~]
  [~ ~ c4 ~ ~ ~ b3 ~] [~ ~ a3 ~ ~ ~ ~ ~]
>`).s("sine").decay(0.3).sustain(0).delay(0.55).delaytime(0.375).room(0.7).gain(0.35).orbit(2)
