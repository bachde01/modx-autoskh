using AssemblyCSharp.Mod;
using System;
using System.Collections.Generic;

public partial class PickMobController
{
    private static int _tileGraphMapId = -1;
    private static int _tileGraphW = 0;
    private static int _tileGraphH = 0;
    private static int[] _bfsParent;
    private static int[] _bfsVisGen;
    private static int[] _bfsQueue;
    private static int _bfsGen = 0;
    private static readonly List<int> _tilePath = new List<int>(64);
    private static int _tilePathEndCell = -1;
    private static long _lastStepMoveAt = 0;

    private static readonly int[] _nearDx = new int[] { 0, 0, -1, 1, 0, -1, 1, -1, 1, 0, -2, 2 };
    private static readonly int[] _nearDy = new int[] { -1, -2, 0, 0, 1, -1, -1, 1, 1, -3, 0, 0 };

    private static void ResetTilePathIfMapChanged()
    {
        if (_tileGraphMapId != TileMap.mapID || _tileGraphW != TileMap.tmw || _tileGraphH != TileMap.tmh)
        {
            _tileGraphMapId = TileMap.mapID;
            _tileGraphW = TileMap.tmw;
            _tileGraphH = TileMap.tmh;
            _tilePath.Clear();
            _tilePathEndCell = -1;
        }
    }

    private static int ResolveCombatStandY(int x, int y, int maxVerticalOffset)
    {
        int ty = y > 0 ? y : 24;
        if (TileMap.pxh > 0 && (TileMap.tileTypeAtPixel(x, ty) & 2) == 0)
        {
            int landY = GameEvents.FindLandingY(x, ty);
            if (landY > 0 && landY < TileMap.pxh && TileMap.tileTypeAt(x, landY, 2) &&
                Res.abs(landY - ty) <= maxVerticalOffset)
            {
                return landY;
            }
        }
        return ty;
    }

    private static void StabilizeCharStand(global::Char myChar)
    {
        myChar.currentMovePoint = null;
        if (myChar.vMovePoints != null) myChar.vMovePoints.removeAllElements();
        myChar.cvx = 0;
        myChar.cvy = 0;
        myChar.delayFall = 0;
        if (myChar.statusMe != 14 && myChar.statusMe != 5 && myChar.statusMe != 16)
        {
            myChar.statusMe = 1;
        }
    }

    private static bool IsWalkableTileCell(int cell)
    {
        return TileMap.types != null && cell >= 0 && cell < TileMap.types.Length && TileMap.types[cell] == 0;
    }

    private static int FindNearestWalkableCell(int tx, int ty, int w, int h)
    {
        if (tx < 0) tx = 0; else if (tx >= w) tx = w - 1;
        if (ty < 0) ty = 0; else if (ty >= h) ty = h - 1;
        int cell = ty * w + tx;
        if (IsWalkableTileCell(cell)) return cell;
        for (int i = 0; i < _nearDx.Length; i++)
        {
            int nx = tx + _nearDx[i];
            int ny = ty + _nearDy[i];
            if (nx >= 0 && nx < w && ny >= 0 && ny < h)
            {
                int nc = ny * w + nx;
                if (IsWalkableTileCell(nc)) return nc;
            }
        }
        return -1;
    }

    private static bool BuildTilePathBFS(int startCell, int endCell, int w, int h)
    {
        _tilePath.Clear();
        _tilePathEndCell = -1;
        int total = w * h;
        if (total <= 0 || TileMap.types == null || TileMap.types.Length < total) return false;
        if (_bfsParent == null || _bfsParent.Length < total)
        {
            _bfsParent = new int[total];
            _bfsVisGen = new int[total];
            _bfsQueue = new int[total];
            _bfsGen = 0;
        }
        _bfsGen++;
        if (_bfsGen >= int.MaxValue - 2)
        {
            Array.Clear(_bfsVisGen, 0, _bfsVisGen.Length);
            _bfsGen = 1;
        }

        int gen = _bfsGen;
        int head = 0, tail = 0;
        _bfsVisGen[startCell] = gen;
        _bfsParent[startCell] = -1;
        _bfsQueue[tail++] = startCell;

        bool found = (startCell == endCell);
        while (head < tail && !found)
        {
            int cur = _bfsQueue[head++];
            int cx = cur % w;
            int cy = cur / w;

            bool lOk = cx > 0 && TileMap.types[cur - 1] == 0;
            bool rOk = cx < w - 1 && TileMap.types[cur + 1] == 0;
            bool uOk = cy > 0 && TileMap.types[cur - w] == 0;
            bool dOk = cy < h - 1 && TileMap.types[cur + w] == 0;

            if (lOk && TryEnqueueBfs(cur - 1, cur, endCell, gen, ref tail)) { found = true; break; }
            if (rOk && TryEnqueueBfs(cur + 1, cur, endCell, gen, ref tail)) { found = true; break; }
            if (uOk && TryEnqueueBfs(cur - w, cur, endCell, gen, ref tail)) { found = true; break; }
            if (dOk && TryEnqueueBfs(cur + w, cur, endCell, gen, ref tail)) { found = true; break; }
            if (uOk && lOk && TileMap.types[cur - w - 1] == 0 && TryEnqueueBfs(cur - w - 1, cur, endCell, gen, ref tail)) { found = true; break; }
            if (uOk && rOk && TileMap.types[cur - w + 1] == 0 && TryEnqueueBfs(cur - w + 1, cur, endCell, gen, ref tail)) { found = true; break; }
            if (dOk && lOk && TileMap.types[cur + w - 1] == 0 && TryEnqueueBfs(cur + w - 1, cur, endCell, gen, ref tail)) { found = true; break; }
            if (dOk && rOk && TileMap.types[cur + w + 1] == 0 && TryEnqueueBfs(cur + w + 1, cur, endCell, gen, ref tail)) { found = true; break; }
        }
        if (!found) return false;

        int node = endCell;
        int guard = 0;
        while (node != -1 && guard++ <= total)
        {
            _tilePath.Add(node);
            if (node == startCell) break;
            node = _bfsParent[node];
        }
        _tilePath.Reverse();
        _tilePathEndCell = endCell;
        return _tilePath.Count > 0;
    }

    private static bool TryEnqueueBfs(int next, int parent, int endCell, int gen, ref int tail)
    {
        if (_bfsVisGen[next] == gen) return false;
        _bfsVisGen[next] = gen;
        _bfsParent[next] = parent;
        _bfsQueue[tail++] = next;
        return next == endCell;
    }

    // Di chuyển từng bước tối đa 3 ô (~72px) mỗi 200ms theo đồ thị ô trống (chuẩn Mod PC AutoTrainModule khi NoTDLT).
    // Trả về true nếu đã xử lý/đang chờ bước đi, false nếu đã vào trong phạm vi mục tiêu.
    private static bool StepWalkNoTDLT(global::Char myChar, int dstX, int dstY, int rangeX, int rangeY, long now)
    {
        if (myChar == null) return false;
        int effDstX = dstX;
        int rawDstY = dstY > 0 ? dstY : 24;
        int effDstY = ResolveCombatStandY(dstX, rawDstY, System.Math.Min(rangeY, 48));
        if (Res.abs(effDstX - myChar.cx) <= rangeX && Res.abs(effDstY - myChar.cy) <= rangeY &&
            (effDstY == rawDstY || Res.abs(rawDstY - myChar.cy) <= rangeY))
        {
            if (myChar.statusMe == 4 || myChar.statusMe == 10)
            {
                StabilizeCharStand(myChar);
            }
            return false;
        }
        if (now - _lastStepMoveAt < 200L)
        {
            if (myChar.statusMe == 4 || myChar.statusMe == 10)
            {
                StabilizeCharStand(myChar);
            }
            return true;
        }
        _lastStepMoveAt = now;
        int prevX = myChar.cx;
        int prevY = myChar.cy;
        ResetTilePathIfMapChanged();

        int w = TileMap.tmw;
        int h = TileMap.tmh;
        int sz = TileMap.size > 0 ? TileMap.size : 24;
        bool moved = false;

        if (w > 0 && h > 0 && TileMap.types != null && TileMap.types.Length >= w * h)
        {
            int curTx = myChar.cx / sz;
            int curTy = (myChar.cy - 1) / sz;
            int dstTx = effDstX / sz;
            int dstTy = (effDstY - 1) / sz;
            int startCell = FindNearestWalkableCell(curTx, curTy, w, h);
            int endCell = FindNearestWalkableCell(dstTx, dstTy, w, h);

            if (startCell >= 0 && endCell >= 0)
            {
                int curIdx = -1;
                if (_tilePathEndCell == endCell && _tilePath.Count > 1)
                {
                    for (int s = 0; s < _tilePath.Count - 1; s++)
                    {
                        if (_tilePath[s] == startCell) { curIdx = s; break; }
                    }
                }
                if (curIdx < 0 && BuildTilePathBFS(startCell, endCell, w, h))
                {
                    curIdx = 0;
                }
                if (curIdx >= 0 && _tilePath.Count > 1)
                {
                    int steps = 0;
                    while (curIdx + 1 < _tilePath.Count && steps < 3)
                    {
                        curIdx++;
                        int nv = _tilePath[curIdx];
                        myChar.cx = (nv % w) * sz + sz / 2;
                        myChar.cy = (nv / w + 1) * sz;
                        moved = true;
                        steps++;
                        if (Res.abs(effDstX - myChar.cx) <= rangeX && Res.abs(effDstY - myChar.cy) <= rangeY &&
                            (effDstY == rawDstY || Res.abs(rawDstY - myChar.cy) <= rangeY))
                        {
                            break;
                        }
                    }
                }
            }
        }

        if (!moved)
        {
            int dx = effDstX - myChar.cx;
            int dy = effDstY - myChar.cy;
            int stepX = dx > 60 ? 60 : (dx < -60 ? -60 : dx);
            int stepY = dy > 60 ? 60 : (dy < -60 ? -60 : dy);
            myChar.cx += stepX;
            myChar.cy = System.Math.Max(24, myChar.cy + stepY);
        }

        StabilizeCharStand(myChar);
        if (myChar.cx != prevX || myChar.cy != prevY)
        {
            Service.gI().charMove();
        }
        return true;
    }
}
