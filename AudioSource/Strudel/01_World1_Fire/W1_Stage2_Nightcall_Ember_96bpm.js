setcps(96/60/4)
const flow = slider(880, 200, 3400)

// 1. Base Pulse: Classic Nightcall 8th-note pulsing analog bass (8-bar)
$: note(`<
  a1*8 a1*8 f1*8 f1*8
  d1*8 d1*8 e1*8 e1*4 g1*4
>`).s("supersaw").lpf(flow).lpq(3).distort(0.24)
  .decay(0.22).sustain(0.36).room(0.42).gain(0.66).orbit(2)

// 2. Drive: Huge slow 80s kick + cavernous gated midnight snare/clap
$: s("bd*4").lpf(420).distort(0.12).gain(1.04).duck("2").duckdepth(0.76).duckattack(0.18)
$: s("~ [sd,cp] ~ [sd,cp]").lpf(2800).room(0.78).gain(0.76)

// 3. Gate / Checkpoint Layer: Wide brooding neon dashboard pads
$: note(`<
  [a2,e3,a3,c4] [a2,e3,a3,c4] [f2,c3,f3,a3] [f2,c3,f3,a3]
  [d2,a2,d3,f3] [d2,a2,d3,f3] [e2,b2,e3,g#3] [e2,b2,e3,g3]
>`).s("supersaw").lpf(flow).lpq(1.5).attack(0.35).sustain(0.82).release(1.1)
  .room(0.84).gain(0.32).orbit(2)

// 4. Midnight Arp: Haunted echoing 80s arpeggio
$: note(`<
  [a3 e4 a4 c5 e4 a4 c5 e5] [a3 e4 a4 c5 e4 a4 b4 e4]
  [f3 c4 f4 a4 c4 f4 a4 c5] [f3 c4 f4 a4 c4 f4 g4 c4]
  [d3 a3 d4 f4 a3 d4 f4 a4] [d3 a3 d4 f4 a3 d4 e4 a3]
  [e3 b3 e4 g#4 b3 e4 g#4 b4] [e3 b3 e4 g4 b3 e4 g4 b4]
>`).s("triangle").lpf(flow).lpq(2.5).decay(0.24).sustain(0)
  .delay(0.55).delaytime(0.375).delayfeedback(0.48).room(0.8).pan(sine.slow(6)).gain(0.38).orbit(2)

// 5. Flow Overdrive: Slow sultry 16th hi-hat shimmer
$: s("[hh hh oh hh]*2").hpf(4800).room(0.5).gain(0.2)
