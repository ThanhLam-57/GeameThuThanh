using System;
using UnityEngine;

namespace GameThuThanh.Units
{
    /// <summary>
    /// Chạy hoạt ảnh flipbook cho unit: một SpriteRenderer cho thân,
    /// một SpriteRenderer con cho mask (tô màu đội).
    /// </summary>
    public class UnitSpriteAnimator : MonoBehaviour
    {
        public SpriteRenderer body;
        public SpriteRenderer mask;
        [Tooltip("Sheet Mask là mask hiệu ứng (máu / hoá undead), không phải màu đội. Mặc định tắt.")]
        public bool showMask = false;
        [Tooltip("Sprite gốc quay mặt sang trái (bộ hiện tại quay phải)")]
        public bool artFacesLeft = false;
        [Tooltip("Unit thấp hơn (y nhỏ hơn) vẽ đè lên unit phía trên")]
        public bool sortByY = true;
        [Tooltip("Hệ số tốc độ hoạt ảnh")]
        public float speed = 1f;

        public bool FacingLeft { get; private set; }
        public float CurrentClipDuration => _clip != null ? _clip.Duration / Mathf.Max(0.01f, speed) : 0f;

        public UnitSkin Skin { get; private set; }
        public UnitAnimState State { get; private set; }

        /// <summary>Gọi khi một clip không lặp (vd. Attack) chạy xong.</summary>
        public event Action<UnitAnimState> ClipFinished;

        private SpriteAnimClip _clip;
        private float _time;
        private bool _finished;

        public void SetSkin(UnitSkin skin)
        {
            Skin = skin;
            Play(State, true);
        }

        public void SetTeamColor(Color color)
        {
            if (mask != null) mask.color = color;
        }

        public void SetFacing(bool faceLeft)
        {
            FacingLeft = faceLeft;
            bool flip = faceLeft != artFacesLeft;
            if (body != null) body.flipX = flip;
            if (mask != null) mask.flipX = flip;
        }

        public void Play(UnitAnimState state, bool restart = false)
        {
            if (!restart && state == State && _clip != null && !_finished) return;
            State = state;
            _clip = Skin?.Get(state);
            _time = 0f;
            _finished = false;
            ApplyFrame(0);
        }

        private void Update()
        {
            if (_clip == null || !_clip.IsValid || _finished) return;

            _time += Time.deltaTime * speed;
            int count = _clip.frames.Length;
            int index = Mathf.FloorToInt(_time * _clip.fps);

            if (index >= count)
            {
                if (_clip.loop)
                {
                    index %= count;
                }
                else
                {
                    index = count - 1;
                    _finished = true;
                    ApplyFrame(index);
                    ClipFinished?.Invoke(State);
                    return;
                }
            }
            ApplyFrame(index);
        }

        private void LateUpdate()
        {
            if (!sortByY || body == null) return;
            int order = Mathf.RoundToInt(-transform.position.y * 100f) * 4;
            body.sortingOrder = order;
            if (mask != null) mask.sortingOrder = order + 1;
        }

        private void ApplyFrame(int index)
        {
            if (_clip == null || !_clip.IsValid) return;
            if (body != null) body.sprite = _clip.frames[index];
            if (mask != null)
            {
                bool hasMask = showMask && _clip.maskFrames != null && index < _clip.maskFrames.Length;
                mask.enabled = hasMask;
                if (hasMask) mask.sprite = _clip.maskFrames[index];
            }
        }
    }
}
