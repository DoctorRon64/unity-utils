using UnityEngine;

namespace Utility {
    public static class CheckGround {
        public static bool Check(Vector2 _pos, float _offset, Vector2 _size, LayerMask _layers) {
            Vector2 point = _pos + Vector2.down * _offset;
            return Physics2D.OverlapBox(point, _size, 0f, _layers);
        }   
    }
}
