# Numeric kernels, SIMD and specialization

## Select the simplest solution

- Start with System.Numerics or an existing optimized BCL bulk operation. Consider TensorPrimitives for suitable numeric workloads only when available without an unapproved dependency. Compare a straightforward scalar implementation first.
- Measure real geometry, transform, texture or entity workloads, including small and unaligned inputs. Choose Vector<T> or fixed-width Vector128/256/512 based on observed target performance and supported instruction sets, rather than assuming a wider register is always better.
- Use safe span/vector operations where possible. A loop that checks the remaining span length then loads and advances by the vector width can help the selected compiler reason about bounds. Confirm actual codegen instead of assuming bounds checks disappeared.
- Use supported horizontal reductions and vector shuffle/unpack helpers instead of repeated dynamic lane indexing when it measurably helps. Prefer portable vector helpers over ISA-specific implementations where performance is comparable.
- For reductions that are truly idempotent, overlapping a final vector load can be a candidate when bounds and semantics permit. It is not valid for sums or counts where processing twice changes the result.
- Provide fallback paths for unsupported ISA or width when needed. Do not make AVX-512 or other host-specific instructions a distribution requirement without approval.
- Static abstract interface members with struct policies can specialize reusable numeric kernels without duplicating source. Verify actual dispatch, inlining and constant-folding. Value-type specializations can increase native code and instruction-cache pressure, especially in AOT.
- Use unsafe vector loads or pointer arithmetic only with explicit bounds, alignment, lifetime and initialization contracts plus comparative evidence.

## Correctness and determinism

- Compare to a scalar reference as appropriate. Test empty and tiny input, sizes around vector widths, misalignment, tails, boundary values, overflow, aliasing and every selectable fallback.
- Test NaN, infinities, signed zero and rounding where the operation's domain requires them. SIMD, FMA and different reduction order may produce different floating-point results.
- State the required result contract (exact integer/bitwise result, specified error tolerance, or deterministic simulation order). Do not weaken a contract to improve a benchmark; do not promise cross-ISA floating-point determinism without evidence.
- Test the intended ISA paths using supported runtime controls or target hardware; record unavailable paths. Do not assume a JIT ISA switch covers Native AOT code.
