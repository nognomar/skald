# Allocations and memory

Use these techniques where the workload and ownership contract justify them. Measure allocation rate and live memory, not only allocated bytes of an isolated method.

## Representation and locality

- Choose data layout by the actual access pattern. Compare array-of-structs and struct-of-arrays for bulk entity or geometry processing; prefer contiguous traversal and avoid unnecessary pointer chasing. Do not assume that SoA, a struct, or a flat array is universally faster.
- Consider flat arrays or jagged arrays instead of multidimensional arrays in hot loops. Measure indexing, bounds checks, locality and the cost of representing dimensions correctly.
- Avoid copying large value types inadvertently. Investigate passing by `in` or `ref readonly` when appropriate, including defensive copies of mutable structs. Do not sacrifice lifetime safety for reduced copying.
- Inspect repeated boxing, interface enumeration, closures and temporary arrays. Static lambdas and state-passing APIs can avoid captures; optimize actual hot call sites, not all uses of delegates.
- For immutable primitive lookup data, consider a static `ReadOnlySpan<T>` collection expression backed by metadata. Confirm the compiler produces the intended representation; do not expose mutable static arrays as immutable contracts.

## Collections and spans

- Prefer existing BCL bulk operations such as CopyTo, Clear, Fill, SequenceEqual, IndexOf and IndexOfAny to equivalent handwritten loops. Use Contains when only membership is needed.
- Use Span/ReadOnlySpan over existing memory where lifetime permits. Avoid unnecessary ToArray, substring and copying conversions.
- CollectionsMarshal.AsSpan can expose the backing storage of a List without copying. Keep the span within the owner's lifetime; do not resize, add, remove, or concurrently mutate the list while the span is in use.
- Consider FrozenDictionary/FrozenSet when the data is built once and read frequently enough to amortize construction. Preserve equality and ordering semantics; use ordinary collections for mutable workloads.
- For string-keyed maps, inspect alternate span lookup when the comparer supports it; use TryGetAlternateLookup if support is uncertain. Preserve equality semantics.
- Implement consistent equality and hashing for value-type map/set keys; test equality and collision behavior. Do not serialize GetHashCode as a stable identity across runs.

## Ownership, pooling and native memory

- First establish whether repeated allocations or GC contribute materially to the workload. Avoid allocation solely to avoid an allocation counter; long-lived retained memory and native allocation overhead matter too.
- ArrayPool is permitted, but only with an explicit single-return owner, a defined logical used length, cleanup on failure, and no access after return. Rented storage may contain old data; clear where semantics or confidentiality require it.
- Do not use unbounded pools, large stackallocs based on uncontrolled input, or stackalloc in a repeated loop without considering stack growth. Initialize all data before exposing it.
- Compare managed allocations, retained heap, working set and native/GPU memory. A zero managed-allocation result says nothing about native resource costs or leaks.
- Unsafe and custom native allocation are not forbidden. Establish ownership, alignment, length, bounds, aliasing, initialization and failure cleanup; verify equivalent behavior and benchmark against the safe baseline.
