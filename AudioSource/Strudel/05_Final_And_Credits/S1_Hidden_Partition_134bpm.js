setcps(134/60/4)
const flow = slider(1600, 280, 5600)

// 1. Base Pulse: Corrupted acid bassline (F# minor, 8-bar)
$: note(`<
  [f#1 f#2 f#1 ~ f#1 a1 c#2 f#1] [f#1 f#2 f#1 ~ e1 f#1 g1 f#1]
  [d1 d2 d1 ~ d1 f#1 a1 d1] [c#1 c#2 c#1 ~ c#1 e1 g#1 c#1]
  [f#1 f#2 f#1 ~ f#1 c#2 b1 a1] [g1 g2 g1 ~ f#1 e1 d1 c#1]
  [b0 b1 b0 ~ d1 f#1 b1 d1] [c#1 c#2 c#1 g1 f#1 e1 d1 c#1]
>`).s("sawtooth").lpf(flow).lpq(7.5).distort(0.55)
  .decay(0.13).sustain(0.2).gain(0.66).orbit(2)

// 2. Drive: Tight glitch club kick + crisp snapped clap/rim
$: s("<[bd*4] [bd*4] [bd*4] [bd bd bd ~ bd ~ bd*2 ~]>").distort(0.25).gain(1.06).duck("2").duckdepth(0.82).duckattack(0.1)
$: s("~ [sd,cp] ~ [sd,rim]").crush(6).room(0.38).gain(0.76)

// 3. Gate / Checkpoint Layer: Eerie acid memory arp
$: note(`<
  [f#4 c#5 a4 f#4]*2 [g4 c#5 b4 g4]*2
  [f#4 d5 a4 f#4]*2 [e#4 c#5 g#4 e#4]*2
  [f#4 a4 c#5 f#5]*2 [g4 b4 d5 g5]*2
  [b4 d5 f#5 b5]*2 [c#5 g#4 e#4 c#4]*2
>`).s("sawtooth").lpf(flow).lpq(8.5).decay(0.1).sustain(0).delay(0.38).delaytime(0.25).delayfeedback(0.48).pan(sine.slow(3)).gain(0.36).orbit(2)

// 4. Flow Overdrive: Bitcrushed 16th data-stream hats
$: s("hh*16").hpf(4800).crush(5).gain(0.24)
