// Benchmark runs for the Delay Constrained Shortest Path (DCSP) on layered acyclic digraph (lDAG) (DCSPonlDAGs) problem.
// The program generates random lDAGs and measures the performance of various DCSP dual algorithms

using CSP.DCSP_lDAGs.Dual;
using Runner;

new BenchmarkProgram<Benchmark, BenchmarkParameters>(new Benchmark()).Run(args);