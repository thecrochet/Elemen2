setcps(102/60/4)
const flow = slider(760, 180, 2900)

// 1. Base Pulse: Deep patient heist-tension bassline (8-bar)
$: note(`<
  [d1*8] [d1*8] [bb0*8] [bb0*8]
  [g0*8] [g0*8] [a0*8] [a0*4 c1*4]
>`).s("sawtooth").lpf(flow).lpq(3.5).distort(0.3)
  .decay(0.24).sustain(0.38).room(0.45).gain(0.68).orbit(2)

// 2. Drive: Relentless mechanical clock tick + heavy tense heartbeat kick
$: s("bd ~ ~ ~ bd ~ ~ ~").lpf(300).distort(0.18).gain(1.12)
  .duck("2").duckdepth(0.7).duckattack(0.19)
$: s("[rim ~ rim ~]*4").bpf(1950).delay(0.35).delaytime(0.25).room(0.62).gain(0.42)
$: s("~ ~ ~ [sd,cp]").lpf(2200).room(0.82).gain(0.64)

// 3. Gate / Checkpoint Layer: Stark slow noir synth chords
$: note(`<
  [d2,a2,f3] [d2,a2,f3] [bb1,f2,d3] [bb1,f2,d3]
  [g1,d2,bb2] [g1,d2,bb2] [a1,e2,c#3] [a1,e2,c3]
>`).s("supersaw").lpf(flow).lpq(2).attack(0.55).sustain(0.82).release(1.4)
  .room(0.86).gain(0.3).orbit(2)

// 4. Flow Overdrive: Cold repeating 4-note heist pulse motif
$: note(`<
  [d4 ~ a3 ~ f4 ~ a3 ~] [d4 ~ a3 ~ e4 ~ a3 ~]
  [d4 ~ bb3 ~ f4 ~ bb3 ~] [d4 ~ bb3 ~ c4 ~ bb3 ~]
  [d4 ~ g3 ~ bb3 ~ g3 ~] [d4 ~ g3 ~ c4 ~ g3 ~]
  [c#4 ~ a3 ~ e4 ~ a3 ~] [c4 ~ a3 ~ e4 ~ a3 ~]
>`).s("triangle").lpf(flow).decay(0.2).sustain(0)
  .delay(0.5).delaytime(0.375).delayfeedback(0.5).room(0.78).gain(0.38).orbit(2)
