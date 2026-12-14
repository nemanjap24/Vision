"""Creates the fixed-size copy of the Robust Video Matting model used with CoreML on macOS.

The original model accepts any frame size. CoreML cannot run such a graph in one piece, which makes it
slower than the CPU. Vision always feeds 640x360 frames at ratio 0.5, so the sizes can be baked in.

    pip install onnx onnxsim
    python tools/make_coreml_model.py
"""
from pathlib import Path

import numpy as np
import onnx
from onnx import numpy_helper
from onnxsim import simplify

MODELS = Path(__file__).resolve().parent.parent / "src" / "Vision.Core" / "Assets" / "Models"
STATES = {"r1": [1, 16, 90, 160], "r2": [1, 20, 45, 80], "r3": [1, 40, 23, 40], "r4": [1, 64, 12, 20]}
INPUTS = {"src": [1, 3, 360, 640], **{f"{name}i": shape for name, shape in STATES.items()}}
OUTPUTS = {"fgr": [1, 3, 360, 640], "pha": [1, 1, 360, 640], **{f"{name}o": shape for name, shape in STATES.items()}}


def set_shape(value, shape):
    dims = value.type.tensor_type.shape
    dims.ClearField("dim")
    for size in shape:
        dims.dim.add().dim_value = size


model = onnx.load(MODELS / "rvm_mobilenetv3_fp32.onnx")
graph = model.graph
for value in list(graph.input):
    if value.name == "downsample_ratio":
        graph.input.remove(value)
        graph.initializer.append(numpy_helper.from_array(np.array([0.5], np.float32), value.name))
    else:
        set_shape(value, INPUTS[value.name])
for value in graph.output:
    set_shape(value, OUTPUTS[value.name])
del graph.value_info[:]

simplified, ok = simplify(model)
assert ok, "the simplified model does not match the original"
onnx.save(simplified, MODELS / "rvm_mobilenetv3_fp32_coreml.onnx")
