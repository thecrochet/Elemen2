setcps(140/60/4)
const flow = slider(2100, 340, 6500)

// 1. Molten Boiling Bass (F Minor 16-bar journey)
$: note(`<
  [f1 ~ f1 f1 ~ f1 ab1 g1] [f1 ~ f1 f1 ~ eb1 c1 eb1] [db1 ~ db1 db1 ~ db1 eb1 db1] [c1 ~ c1 c1 eb1 f1 g1 c2]
  [f1 f1 f2 f1]*4 [eb1 eb1 eb2 eb1]*4 [db1 db1 db2 db1]*4 [c1 c1 c2 c1 eb1 eb1 g1 c2]*2
  [ab1 ab2]*8 [eb1 eb2]*8 [bb0 bb1]*8 [f1 f2 eb1 eb2]*4
  [db1 db1 db2 db1]*4 [eb1 eb1 eb2 eb1]*4 [f1 f1 f2 f1]*4 [c1 c2 db1 db2 eb1 eb2 g1 c2]*2
>`).s("supersaw").lpf(flow).lpq(6).distort(0.62)
  .decay(0.12).sustain(0.24).gain(0.7).orbit(2)

// 2. Drive: Relentless Overheat Beat
$: s(`<
  [bd ~ ~ bd ~ ~ bd ~] [bd ~ ~ bd ~ ~ bd ~] [bd ~ bd ~ bd ~ bd ~] [bd*4]
  [bd*4] [bd*4] [bd*4] [bd bd bd*2 bd*2]
  [bd*4] [bd*4] [bd*4] [bd*4]
  [bd*4] [bd*4] [bd*4] [bd bd bd*2 bd*4]
>`).distort(0.3).gain(1.14).duck("2").duckdepth(0.82).duckattack(0.1)

$: s(`<
  [~ ~ rim ~] [~ ~ rim*2 ~] [~ [sd,cp] ~ rim] [~ [sd,cp] sd*2 [sd,cp]*2]
  [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] sd*2 [sd,cp]*2]
  [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]]
  [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [sd*4 [sd,cp]*4]
>`).distort(0.2).room(0.4).gain(0.84)

// 3. Pressurized Heat-Pipe Drone & Swelling Chorus Brass
$: note(`<
  [f2,c3] [eb2,bb2] [db2,ab2] [c2,g2]
  [f2,c3,ab3] [eb2,bb2,g3] [db2,ab2,f3] [c2,g2,e3]
  [ab2,eb3,c4] [eb2,bb2,g3] [bb2,f3,db4] [f2,c3,ab3]
  [db2,ab2,f3] [eb2,bb2,g3] [f2,c3,ab3] [c2,g2,e3,c4]
>`).s("supersaw").lpf(saw.range(450, 3800).slow(16)).lpq(4.5)
  .attack(0.15).sustain(0.85).release(0.6).room(0.65).gain(0.3).orbit(2)

// 4. Molten Sparks Arp + Melodic Heroic Lead
$: note(`<
  [f4 ~ c4 ab4 ~ g4 f4 c4] [eb4 ~ bb3 g4 ~ f4 eb4 bb3] [db4 ~ ab3 f4 ~ eb4 db4 ab3] [c4 ~ g3 e4 ~ g4 c5 g4]
  [f4 ab4 c5 f5]*2 [eb4 g4 bb4 eb5]*2 [db4 f4 ab4 db5]*2 [c4 e4 g4 c5]*2
  [c5 ~ ~ eb5 ~ c5 ~ ab4] [bb4 ~ ~ eb5 ~ bb4 ~ g4] [db5 ~ ~ f5 ~ eb5 ~ db5] [c5 ~ ~ ~ bb4 ~ ~ ~]
  [f5 ~ ~ ab5 ~ f5 ~ db5] [g5 ~ ~ bb5 ~ g5 ~ eb5] [ab5 ~ ~ f5 ~ c5 ~ f5] [g5 ~ ~ e5 c5 ~ g4 ~]
>`).s("sawtooth").lpf(flow).lpq(5).distort(0.28)
  .decay(0.26).sustain(0.18).delay(0.35).delaytime(0.25).room(0.55).gain(0.42).orbit(2)

// 5. Sizzling Overheat Hats
$: s("hh*16").hpf(5000).crush(6).gain(0.24)
