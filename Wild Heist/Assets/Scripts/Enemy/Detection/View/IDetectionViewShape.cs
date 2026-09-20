using System.Collections.Generic;
using UnityEngine;

public interface IDetectionViewShape
{
    bool CloseLoop { get; }

    void BuildPerimeter(in DetectionViewContext context, List<Vector3> perimeter);
}
