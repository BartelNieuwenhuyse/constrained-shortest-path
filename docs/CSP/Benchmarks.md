# Benchmark results

Results of benchmark runs of the solvers in this repository on randomly generated layered acyclic digraph instances. This page is updated as runs are added.

## Solver overview

### Dual solvers

Solvers that solve the dual problem are described in [Lagrange-Dual](Lagrange-Dual.md).

| Solver name | Variant | Code entry point |
| ----------- | ------- | ---------------- |
| larac | LARAC | run_larac |
| larac_tie | LARAC with tie-breaking | run_larac_tie |

### Depth first label setting

Solvers in the category depth first label setting are described in [Labeling-DFS](Labeling-DFS.md).

| Solver name | Variant | Pruning | Code entry point |
| ----------- | ------- | ------- | ----------- |
| dfs_dom | Pulse-style | f + wb + dom | run_dfs_dominance |
| dfs_dual | LRE-style | f + wb + lb | run_dfs_dual |
| dfs_back_dom | Backward dominance | f + wb + bd | run_dfs_back_dominance |
| dfs_eq | Delay completion equivalence | f + dce | run_dfs_delay_completion_equivalence |
| dfs_eq_weight | Weight completion equivalence | f + wce | run_dfs_weight_completion_equivalence |

The pruning rules are defined in [Pruning](Labeling.md#pruning): `f` = feasibility, `wb` = weight bound, `lb` = Lagrangian bound, `dom` = dominance, `bd` = backward dominance, `dce` = delay completion equivalence, `wce` = weight completion equivalence.

## Results

The full results can be found in the [result](results/) folder. There you can also find benchmark parameters and the environment on which it was run. Run times are taken from the `Benchmark` build run and label counts from the `Release` build run; both used the same seed and instances. Solvers that did not finish within a 10-minute timeout are shown with a hyphen.

### Graph instances

The following metrics are expressions of the problem size.

| Id | nodes | edges | width | height |
| -- | ----- | ----- | ----- | ------ |
| S.2 | 250 | 736 | 12 | 25 |
| S.10 | 2059 | 5989 | 64 | 39 |
| S.14 | 1004 | 2918 | 32 | 37 |
| S.15 | 2813 | 8279 | 65 | 50 |
| S.16 | 1474 | 4372 | 44 | 40 |
| S.19 | 2848 | 8304 | 69 | 50 |
| S.22 | 1476 | 4337 | 38 | 46 |
| S.25 | 303 | 881 | 16 | 26 |

| Id | nodes | edges | width | height |
| -- | ----- | ----- | ----- | ------ |
| M.3 | 448 | 1286 | 7 | 71 |
| M.4 | 44682 | 133620 | 241 | 198 |
| M.5 | 12759 | 38006 | 156 | 91 |
| M.6 | 16183 | 48365 | 119 | 147 |
| M.13 | 13960 | 41808 | 93 | 163 |
| M.14 | 15046 | 44846 | 137 | 120 |
| M.18 | 6779 | 20073 | 79 | 96 |
| M.19 | 39799 | 118657 | 279 | 155 |

The following metrics express the problem difficulty:

- *correlation*: weight and delay are randomly generated on every edge. A correlation factor is used during the generation: near -1 means that weight and delay are reversely correlated, i.e. when an edge has high weight it has low delay and vice versa. Correlation near 0 means that weight and delay are uniformly random and there is no relation between them.
- *tightness*: the tightness of the constraint is reported as $(D - \underline{d}({p_{s \rightarrow t}}))/(\overline{d}({p_{s \rightarrow t}}) - \underline{d}({p_{s \rightarrow t}}))$ where $D$ is the constraint limit, $\underline{d}({p_{s \rightarrow t}})$ is the least delay path and $\overline{d}({p_{s \rightarrow t}})$ is the delay along the shortest weight path. High values near or above 1 mean the constraint is loose (shortest weight path is near feasible), while low values mean the constraint is tight and forces feasible paths close to the least-delay path.
- *opt gap*: equals $(w^* - \underline{w})/w^*$ where $w^*$ is the weight of the optimal feasible path and $\underline{w}$ is the shortest unconstrained weight path. It measures the cost of the constraint.
- *dual gap*: $(w^* - d^*)/w^*$ where $w^*$ is the weight of the optimal feasible path and $d^*$ is the optimum of the dual problem. It measures how much of the constraint cost is left to explain after the Lagrangian dual. A value of 0 indicates the dual has solved the problem to optimality.

| Id | correlation | tightness | opt gap | dual gap |
| -- | ----------- | --------- | ------- | -------- |
| S.2 | -0.12 | 0.2733 | 0.7250 | 0.1177 |
| S.10 | -0.22 | 0.7833 | 0.2816 | 0.09681 |
| S.14 | -0.9 | 0.9799 | 0.004292 | 0.0005721 |
| S.15 | -0.13 | 0.7389 | 0.05106 | 0.004181 |
| S.16 | -0.98 | 0.4919 | 0.9391 | 0.003996 |
| S.19 | -0.87 | 0.4893 | 0.6315 | 0.002894 |
| S.22 | -0.57 | 0.1646 | 0.8477 | 0.004585 |
| S.25 | -0.28 | 0.9908 | 0.08125 | 0.07553 |

| Id | correlation | tightness | opt gap | dual gap |
| -- | ----------- | --------- | ------- | -------- |
| M.3 | -0.63 | 0.5598 | 0.3983 | 0.001272 |
| M.4 | -0.81 | 0.5076 | 0.6844 | 0.001389 |
| M.5 | -0.24 | 0.9872 | 0.003242 | 0.00271 |
| M.6 | -0.20 | 0.03625 | 0.9382 | 0.009594 |
| M.13 | -0.59 | 0.8302 | 0.3206 | 0.001995 |
| M.14 | -0.88 | 0.4145 | 0.9809 | 0.001595 |
| M.18 | -0.68 | 0.9734 | 0.01862 | 0.005548 |
| M.19 | -0.31 | 0.03031 | 0.9559 | 0.007143 |

### Dual solvers

Run times in milliseconds of the dual solvers:

| Id | larac | larac tie |
| -- | ----- | --------- |
| S.2 | 0.4885 | 0.9488 |
| S.10 | 4.427 | 8.392 |
| S.14 | 2.077 | 4.183 |
| S.15 | 10.69 | 20.1 |
| S.16 | 5.516 | 12.14 |
| S.19 | 5.411 | 11.3 |
| S.22 | 3.895 | 5.6 |
| S.25 | 0.4012 | 0.7044 |

| Id | larac | larac tie |
| -- | ----- | --------- |
| M.3 | 0.4822 | 0.7578 |
| M.4 | 238 | 405 |
| M.5 | 40.08 | 71.13 |
| M.6 | 66.69 | 111.8 |
| M.13 | 66.31 | 138.2 |
| M.14 | 98.64 | 167.4 |
| M.18 | 26.58 | 54.63 |
| M.19 | 165 | 233 |

Number of paths:

| Id | larac | larac tie |
| -- | ----- | --------- |
| S.2 | 7 | 14 |
| S.10 | 7 | 13 |
| S.14 | 7 | 13 |
| S.15 | 8 | 16 |
| S.16 | 9 | 18 |
| S.19 | 8 | 16 |
| S.22 | 8 | 15 |
| S.25 | 6 | 11 |

| Id | larac | larac tie |
| -- | ----- | --------- |
| M.3 | 9 | 17 |
| M.4 | 10 | 20 |
| M.5 | 8 | 15 |
| M.6 | 9 | 17 |
| M.13 | 12 | 24 |
| M.14 | 11 | 22 |
| M.18 | 9 | 18 |
| M.19 | 9 | 17 |

Note: larac tie reports 2 paths for each iteration, once to compute the graph of all smallest cost paths and a second to get one of the two extremes (least delay or shortest weight) on that graph.

### Depth first label setting

Run times in milliseconds of the dfs solvers:

| Id | dfs dual | dfs dom | dfs back dom | dfs eq | dfs eq weight |
| -- | -------- | ------- | ------------ | ------ | ------------- |
| S.2 | 0.653 | 1.101 | 0.963 | 382.7 | 1.159 |
| S.10 | 5.921 | 2.15 | 2.13 | - | 14.04 |
| S.14 | 3.26 | 0.6 | 0.766 | - | 3.018 |
| S.15 | 15.27 | 4.044 | 5.107 | - | 35.14 |
| S.16 | 6.999 | 1073 | 356.7 | 16755 | 113.4 |
| S.19 | 29.84 | 10097 | 3001 | - | 1104 |
| S.22 | 4.655 | 168.9 | 82.31 | - | 30.06 |
| S.25 | 0.799 | 0.144 | 0.209 | 9111 | 0.374 |

| Id | dfs dual | dfs dom | dfs back dom | dfs eq | dfs eq weight |
| -- | -------- | ------- | ------------ | ------ | ------------- |
| M.3 | 13.46 | 1919 | 792.3 | 2391 | 49.81 |
| M.4 | 526.8 | - | - | - | 68619 |
| M.5 | 59.44 | 13.37 | 18.85 | - | 346.7 |
| M.6 | 83.51 | 8212 | 2588 | - | 1812 |
| M.13 | 79.54 | 45225 | 12573 | - | 1788 |
| M.14 | 105.45 | - | 146479 | - | 13540 |
| M.18 | 36.87 | 9.853 | 13.4 | - | 70.33 |
| M.19 | 187.47 | 1107 | 571.3 | 104971 | 619 |

Note: the times reported for dfs dual are the combined time for solving the dual (with `larac`) and the enumeration phase to close the remaining duality gap.

Label count:

| Id | dfs dual | dfs dom | dfs back dom | dfs eq | dfs eq weight |
| -- | -------- | ------- | ------------ | ------ | ------------- |
| S.2 | 684 | 18 603 | 10 830 | 610 425 | 11 363 |
| S.10 | 981 | 35 642 | 25 362 | - | 85 040 |
| S.14 | 108 | 8 923 | 8 401 | - | 20 484 |
| S.15 | 655 | 49 208 | 40 288 | - | 189 840 |
| S.16 | 1 105 | 8 199 469 | 2 331 151 | 7 524 847 | 483 774 |
| S.19 | 300 926 | 41 969 727 | 13 383 376 | - | 2 456 650 |
| S.22 | 603 | 1 529 553 | 587 262 | - | 183 292 |
| S.25 | 816 | 2 817 | 2 689 | 3 283 172 | 3 150 |

| Id | dfs dual | dfs dom | dfs back dom | dfs eq | dfs eq weight |
| -- | -------- | ------- | ------------ | ------ | ------------- |
| M.3 | 178 450 | 13 924 135 | 4 601 534 | 2 518 438 | 249 886 |
| M.4 | 650 723 | - | - | - | 95 745 255 |
| M.5 | 348 | 140 412 | 138 273 | - | 1 366 287 |
| M.6 | 5 144 | 58 008 686 | 14 048 807 | - | 5 634 984 |
| M.13 | 3 366 | 426 424 047 | 100 438 230 | - | 6 606 347 |
| M.14 | 123 532 | - | 489 217 309 | - | 24 165 441 |
| M.18 | 1 882 | 159 355 | 149 566 | - | 352 168 |
| M.19 | 3 289 | 6 901 469 | 2 080 590 | 62 787 799 | 1 861 185 |

### Discussion

The **dual-based** solver (`larac` combined with `dfs_dual`) is the fastest solver on 36 of the 50 instances — 23 of 25 medium, and 13 of 25 small. On the medium set it wins by 1.8–188× (median 22×) and the margin grows with size and with the cost of the constraint. Solving the dual over a single constraint is a relatively easy problem: the larac loop terminates after 5–12 shortest-path solves on every instance, independent of size (7 on the 250-node S.2, 8 on the 39 799-node M.19), and the solve accounts for a median 75 % of `dfs_dual`'s runtime. `larac_tie` costs 1.4–2.2× more, as expected from its two paths per iteration (11–24 versus 6–12).

The remaining duality gap is small in absolute terms: on 21 of the 25 medium instances the dual leaves ≤ 5 % of the constraint cost unexplained (median 1.5 %), and the worst medium value is 0.032 (M.23). On the small set the relative gap is larger — median 9 %, up to 0.184 (S.3) — and it is these instances where `dfs_dual` loses: on 12 of the 25 small instances forward or backward dominance is 1.2–10× faster, and everywhere `dfs_dual` is beaten the dual solve is a few milliseconds of fixed cost against a dominance search that finishes in well under one. The same holds for the two medium exceptions (M.5, M.18), where the constraint is nearly free (opt gap 0.003 and 0.019) and `dom` is 4.4× and 3.7× faster.

Open questions remain in how far the other solvers can close the gap when combined with Lagrangian pruning (or merely warm-started with the dual incumbent), and in how far this carries over to multiple resources, where the dual becomes harder to solve and duality gaps grow — though label setting suffers from exponential growth there as well.

Comparing the two **dominance-based** solvers, backward dominance (`dfs_back_dom`) enumerates fewer labels than forward dominance (`dfs_dom`) on every instance where both finish — 1.05–3.5× on the small set, 1.02–4.7× on the medium set. On the medium set, where label counts are large enough for the saving to matter, this translates into faster runs on all 22 comparable instances (1.1–3.6×). On the small set it converts only half the time (14 of 25): where the label saving drops to 1.02–1.24× the post-recursion implementation (first recurse all edges, then derive the dominators) adds overhead.

**Delay completion equivalence** (`dfs_eq`) is the weakest of the dfs group: it does not finish within the 10-minute timeout on 31 of 50 instances — 21 of 25 medium and 10 of 25 small — and where it does finish it is last but one in 18 of the 19 cases (the exception is S.11, 2.22 ms, which still loses to both dominance solvers at 0.29 and 0.42 ms). It enumerates 10–1 000× more labels than `dfs_eq_weight` on the same instance and takes two to four orders of magnitude longer than `dfs_dual`. It is conceptually clean but not competitive.

**Weight completion equivalence** (`dfs_eq_weight`) completes on all 50 instances and is the strongest direct solver on the tight instances, but its ranking against forward dominance flips with the cost of the constraint. On the medium set it is faster than `dfs_dom` on 18 of the 21 comparable instances, by 1.8–38.5×, with 2.4–73× fewer labels, and it is the only solver in the dfs group that finishes M.4. On the small set the ordering is close to even: `dfs_dom` is faster on 15 of 25, `dfs_eq_weight` on 10. The cases where it loses are the instances where the constraint is cheap: M.5 (opt gap 0.0032: 346.7 ms and 1.37 M labels against 13.37 ms and 140 k) and M.18 (opt gap 0.019: 70.3 against 9.85 ms), and on the small set all 12 instances where it has more labels than dom. A small absolute optimality gap means a good incumbent prunes the feasible space aggressively, while `dfs_eq_weight` must map the entire feasible space. Adding incumbent-driven interval truncation is the obvious next step.
