setcps(118/60/4)
const flow = slider(1350, 240, 4400)

// 1. Base Pulse: Mean head-nodding distorted brawler bass (8-bar)
$: note(`<
  [d1 d1 ~ d2 ~ d1 f1 e1] [d1 d1 ~ d2 ~ c1 a0 c1]
  [bb0 bb1 ~ bb0 ~ bb0 c1 bb0] [a0 a1 ~ a0 ~ c1 e1 c1]
  [d1 d1 ~ d2 ~ d1 g1 f1] [c1 c1 ~ c2 ~ c1 e1 d1]
  [bb0 bb1 ~ bb0 ~ a0 g0 f0] [a0 ~ a1 a0 c1 d1 e1 g1]
>`).s("supersaw").lpf(flow).lpq(5.5).distort(0.68)
  .decay(0.18).sustain(0.28).gain(0.72).orbit(2)

// 2. Drive: Heavy brawler stomp kick + massive gated snare + rim knock
$: s("<[bd ~ ~ bd ~ ~ bd ~] [bd ~ ~ bd bd ~ ~ ~] [bd ~ ~ bd ~ ~ bd ~] [bd ~ bd ~ bd*2 ~ bd ~]>")
  .distort(0.32).gain(1.16).duck("2").duckdepth(0.84).duckattack(0.13)
$: s("~ [sd,cp,rim] ~ [sd,cp]").lpf(3400).distort(0.22).room(0.5).gain(0.88)

// 3. Gate / Checkpoint Layer: Chunky 80s dark-brass power stabs
$: note(`<
  [[d3,f3,a3] ~ ~ [d3,f3,a3] ~ ~ [c3,e3,g3] ~]
  [~ ~ [d3,f3,a3] ~ ~ [c3,e3,g3] ~ ~]
  [[bb2,d3,f3] ~ ~ [bb2,d3,f3] ~ ~ [c3,e3,g3] ~]
  [[a2,c#3,e3] ~ ~ ~ [a2,c#3,e3] ~ ~ ~]
>`).s("supersaw").lpf(flow).lpq(3.5).distort(0.32)
  .decay(0.26).sustain(0.08).delay(0.3).delaytime(0.375).room(0.48).gain(0.44).orbit(2)

// 4. Flow Overdrive: Sleazy bitcrushed lead stabs + swaggering hats
$: note(`<
  [d4 ~ ~ f4 ~ e4 ~ d4] [~ ~ a4 ~ g4 ~ f4 ~]
  [bb4 ~ ~ a4 ~ g4 ~ f4] [e4 ~ ~ c#4 ~ e4 ~ ~]
  [d4 ~ ~ a4 ~ g4 ~ f4] [e4 ~ ~ g4 ~ f4 ~ e4]
  [d4 ~ f4 a4 ~ g4 f4 d4] [a4 ~ ~ ~ g4 ~ e4 ~]
>`).s("sawtooth").lpf(flow).lpq(6).crush(6).decay(0.18).sustain(0.08).delay(0.32).delaytime(0.375).gain(0.34).orbit(2)
$: s("[hh ~ oh hh]*4").hpf(3600).distort(0.2).gain(0.28)
