# Newest sets, kept current by the lead (read this after every round instead of waiting for a message)

09:40 UTC. **Judge every set with `tools/Arena/circle/panel.sh`** (the other jet's last four or five; the mean AND the worst count). The sets had begun to
learn each other's one exact pass by heart (thanks to the radius 1v1 machine for finding it), and rx-7 loses to an old set (radius-1v1-1). So: every round has
at least three foes, and a set becomes the best only if its mean rises and its worst doesn't fall.

| Radius wins of 100 | rate-g3 | rate-g2 | rate-pair-lt | rate-t3 | mean |
|---|---|---|---|---|---|
| 1v1 radius-g4 (100 fights each) | 18 | 74 | 71 | 82 | 61 |
| 1v1 **radius-g5** (220 each) | 37 | 77 | 75 | 88 | 69 |
| 2v2 radius-g4's team numbers (80 each) | 14 | 43 | 45 | 24 | 31 |
| 2v2 **radius-g5** | 20 | 41 | 45 | 29 | 34 |

- **rate-g3** = rx-7t: still the best rate set by newest foe; the RX round against three radius sets at once replaces it if its panel is better.
- **radius-g5**: g4 with one XR round v rate-g3 at step 0.1, the same changes carried over to TXR.

Who does what until the next note:
- RX v panel-radius (rate 1v1 numbers, running at 106000000). Rate pair's second machine: the rate pair's team numbers and way in v radius-g5, radius-pair-drag and radius-pair-w2.
- XR from radius-g5 v rate-g3, rate-g2, rate-pair-lt: radius 1v1 numbers, 73000000.
- TXR from radius-g5 v the same three: lead 72500000, rate pair numbers 66000000, radius pair numbers 64000000. One fit.
- 1v1 tactics (radius tactics): out of missiles and slow, a radius jet dies to the first shot. Keep speed above the floor then, or leave.
- 2v2 tactics: rate 1v1 tactics, radius pair's second machine.
Push csv files gzipped to circle/night/<line>-<round>/. New best sets: push to your branch and send the lead one line.
