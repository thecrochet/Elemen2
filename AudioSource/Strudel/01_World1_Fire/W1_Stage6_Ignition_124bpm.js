setcps(124/60/4)
const flow = slider(1400, 260, 4400)

// 1. Base Pulse: Octave-bouncing gritty supersaw bass
$: note("<[a1 a2]*8 [f1 f2]*8 [c2 c3]*8 [g1 g2]*8>")
  .s("supersaw").lpf(flow).lpq(4).distort(0.35)
  .decay(0.14).sustain(0.2).gain(0.65).orbit(2)

// 2. Drive: Punchy kick + 80s snare/clap
$: s("bd*4").gain(1.0).duck("2").duckdepth(0.75).duckattack(0.12)
$: s("~ [sd,cp] ~ [sd,cp]").room(0.45).gain(0.72)

// 3. Gate / Checkpoint Layer: Sharp 16th acid arp
$: note("<[a3 c4 e4 a4]*4 [f3 a3 c4 f4]*4 [c4 e4 g4 c5]*4 [g3 b3 d4 g4]*4>")
  .s("sawtooth").lpf(flow).lpq(6).decay(0.12).sustain(0)
  .delay(0.35).delaytime(0.375).gain(0.42).orbit(2)

// 4. Flow Overdrive: Offbeat electro hats
$: s("[~ hh]*4").hpf(4500).gain(0.28)
