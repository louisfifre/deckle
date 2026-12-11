cbuffer Params : register(b0)
{
    uint SrcWidth;
    uint SrcHeight;
    uint Cols;
    uint Rows;
    uint IsHdr;
    uint3 Padding;
};

Texture2D<float4> Src : register(t0);
RWByteAddressBuffer Dst : register(u0);

static const uint GroupSide = 16;
static const uint GroupSize = GroupSide * GroupSide;

groupshared float3 Partial[GroupSize];

[numthreads(GroupSide, GroupSide, 1)]
void main(uint3 cell : SV_GroupID, uint3 lane : SV_GroupThreadID, uint index : SV_GroupIndex)
{
    uint x0 = (cell.x * SrcWidth) / Cols;
    uint x1 = ((cell.x + 1) * SrcWidth) / Cols;
    uint y0 = (cell.y * SrcHeight) / Rows;
    uint y1 = ((cell.y + 1) * SrcHeight) / Rows;

    float3 sum = 0;
    for (uint y = y0 + lane.y; y < y1; y += GroupSide)
    {
        for (uint x = x0 + lane.x; x < x1; x += GroupSide)
        {
            sum += Src.Load(int3(x, y, 0)).rgb;
        }
    }

    Partial[index] = sum;
    GroupMemoryBarrierWithGroupSync();

    for (uint stride = GroupSize / 2; stride > 0; stride >>= 1)
    {
        if (index < stride)
        {
            Partial[index] += Partial[index + stride];
        }
        GroupMemoryBarrierWithGroupSync();
    }

    if (index != 0) return;

    uint count = max((x1 - x0) * (y1 - y0), 1u);
    float3 mean = Partial[0] / count;
    uint cellIndex = cell.y * Cols + cell.x;

    if (IsHdr != 0)
    {
        uint r = f32tof16(mean.r);
        uint g = f32tof16(mean.g);
        uint b = f32tof16(mean.b);
        uint a = f32tof16(1.0);
        Dst.Store2(cellIndex * 8, uint2(r | (g << 16), b | (a << 16)));
    }
    else
    {
        uint3 q = (uint3)round(saturate(mean) * 255.0);
        Dst.Store(cellIndex * 4, q.b | (q.g << 8) | (q.r << 16) | (0xFFu << 24));
    }
}
