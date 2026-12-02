public interface IDetectionViewShape
{
    bool CloseLoop { get; }

    void BuildSurface(in DetectionViewContext context, DetectionViewSurface surface);
}
