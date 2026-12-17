setcps(112/60/4)
const flow = slider(1250, 220, 4200)

// 1. Base Pulse: Monstrous Deadcruiser overdriven engine bass (8-bar)
$: note(`<
  [d1 ~ d1 d1 d2 ~ d1 c1] [d1 ~ d1 d1 f1 ~ e1 c1]
  [bb0 ~ bb0 bb0 bb1 ~ bb0 a0] [a0 ~ a0 a0 c1 ~ e1 c1]
  [d1 ~ d1 d1 d2 ~ f1 e1] [c1 ~ c1 c1 c2 ~ e1 d1]
  [bb0 ~ bb0 bb0 a0 ~ g0 f0] [a0 a0 a1 a0 c1 d1 e1 g1]
>`).s("supersaw").lpf(flow).lpq(5.5).distort(0.72)
  .decay(0.2).sustain(0.32).gain(0.74).orbit(2)

// 2. Drive: Heavy chassis stomp kick + massive 80s gated snare
$: s("<[bd ~ ~ bd bd ~ ~ ~] [bd ~ ~ bd bd ~ bd ~] [bd ~ ~ bd bd ~ ~ ~] [bd ~ bd ~ bd*2 ~ bd ~]>")
  .distort(0.34).gain(1.18).duck("2").duckdepth(0.84).duckattack(0.14)
$: s("~ [sd,cp] ~ [sd,cp]").lpf(3200).distort(0.22).room(0.58).gain(0.88)

// 3. Gate / Checkpoint Layer: Menacing Kavinsky low-brass chord slams
$: note(`<
  [[d2,a2,f3] ~ ~ ~ [d2,a2,f3] ~ [c2,g2,e3] ~]
  [~ ~ [d2,a2,f3] ~ ~ ~ [c2,g2,e3] ~]
  [[bb1,f2,d3] ~ ~ ~ [bb1,f2,d3] ~ [c2,g2,e3] ~]
  [[a1,e2,c#3] ~ ~ ~ [a1,e2,e3] ~ ~ ~]
>`).s("supersaw").lpf(flow).lpq(3.5).distort(0.35)
  .decay(0.35).sustain(0.1).room(0.55).gain(0.46).orbit(2)

// 4. Flow Overdrive: Grinding 16th Protovision bass-arp + iron hats
$: note("<[d3 f3 a3 d4]*4 [d3 g3 a3 d4]*4 [bb2 d3 f3 bb3]*4 [a2 c#3 e3 a3]*4>")
  .s("sawtooth").lpf(flow).lpq(6).decay(0.12).sustain(0).delay(0.32).delaytime(0.375).gain(0.3).orbit(2)
$: s("[~ hh]*4").hpf(3600).distort(0.22).gain(0.28)
