namespace ProjectMER.Features;

internal static class DistanceCullingPolicy
{
	internal static void Validate(float showDistance, float hideDistance)
	{
		if (float.IsNaN(showDistance) || float.IsInfinity(showDistance) || showDistance <= 0f)
			throw new ArgumentOutOfRangeException(nameof(showDistance), "Show distance must be finite and positive.");
		if (float.IsNaN(hideDistance) || float.IsInfinity(hideDistance) || hideDistance < showDistance || hideDistance > 100000f)
			throw new ArgumentOutOfRangeException(nameof(hideDistance), "Hide distance must be finite, at least the show distance, and at most 100000.");
	}

	internal static bool IsInRange(float squaredDistance, bool wasInRange, float showDistance, float hideDistance)
	{
		float distance = wasInRange ? hideDistance : showDistance;
		return squaredDistance <= distance * distance;
	}

	internal static bool ShouldObserve(bool allowed, bool cullingEnabled, float squaredDistance, bool wasInRange, float showDistance, float hideDistance) =>
		allowed && (!cullingEnabled || IsInRange(squaredDistance, wasInRange, showDistance, hideDistance));
}
