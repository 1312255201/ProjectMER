using ProjectMER.Features;

int checks = 0;
void Check(bool condition, string message)
{
	checks++;
	if (!condition) throw new Exception(message);
}

// Walk towards, away from, and back towards a model. The dead band must
// preserve visibility rather than oscillating at either threshold.
bool visible = false;
foreach (var step in new[] { (100f, false), (65f, false), (50f, true), (65f, true),
	(80f, true), (80.1f, false), (65f, false), (49f, true) })
{
	visible = DistanceCullingPolicy.IsInRange(step.Item1 * step.Item1, visible, 50f, 80f);
	Check(visible == step.Item2, $"Unexpected visibility at {step.Item1}m.");
}
Check(DistanceCullingPolicy.IsInRange(0f, false, 50f, 80f), "Inside bounds should be visible.");
Check(!DistanceCullingPolicy.IsInRange(float.NaN, true, 50f, 80f), "Invalid positions must not become visible.");
DistanceCullingPolicy.Validate(50f, 80f);
DistanceCullingPolicy.Validate(50f, 50f);
foreach (bool enabled in new[] { false, true })
foreach (bool wasVisible in new[] { false, true })
{
	Check(!DistanceCullingPolicy.ShouldObserve(false, enabled, 0f, wasVisible, 50f, 80f), "Distance filtering bypassed allowlist.");
	Check(DistanceCullingPolicy.ShouldObserve(true, false, 1000000f, wasVisible, 50f, 80f), "Disabling distance filter did not show a distant allowed model.");
	Check(!DistanceCullingPolicy.ShouldObserve(true, true, 1000000f, wasVisible, 50f, 80f), "Enabled distance filter allowed a distant model.");
}
foreach (var invalid in new[] { (0f, 80f), (-1f, 80f), (80f, 50f), (float.NaN, 80f),
	(50f, float.NaN), (float.PositiveInfinity, 80f), (50f, float.PositiveInfinity), (50f, 100001f) })
{
	bool threw = false;
	try { DistanceCullingPolicy.Validate(invalid.Item1, invalid.Item2); }
	catch (ArgumentOutOfRangeException) { threw = true; }
	Check(threw, $"Accepted invalid ranges {invalid}.");
}
Console.WriteLine($"Passed {checks} distance culling checks.");
