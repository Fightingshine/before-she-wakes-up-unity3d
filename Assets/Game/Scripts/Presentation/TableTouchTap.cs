namespace ColdHer.Presentation
{
    internal sealed class TableTouchTap
    {
        private bool _tracking;
        private int _fingerId;
        private float _startX, _startY, _maxDistanceSquared;

        public void Begin(int fingerId, float x, float y, float maxMovement, bool blocked)
        {
            _tracking = !blocked;
            _fingerId = fingerId;
            _startX = x;
            _startY = y;
            _maxDistanceSquared = maxMovement * maxMovement;
        }

        public void Move(int fingerId, float x, float y)
        {
            float dx = x - _startX, dy = y - _startY;
            if (fingerId != _fingerId || dx * dx + dy * dy > _maxDistanceSquared)
                Cancel();
        }

        public bool End(int fingerId, float x, float y, bool blocked)
        {
            Move(fingerId, x, y);
            bool accepted = _tracking && !blocked;
            Cancel();
            return accepted;
        }

        public void Cancel() => _tracking = false;
    }
}
