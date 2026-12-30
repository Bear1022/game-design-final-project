using NeonBreach.AI;
using NeonBreach.Inventory;
using UnityEngine;

namespace NeonBreach.Combat
{
    /// <summary>
    /// 訂閱 EnemySpawner2D.OnAnyEnemyDied，於敵人死亡位置拆分生成磁吸異質碎片（MetaShard）。
    /// </summary>
    public class ShardDropper2D : MonoBehaviour
    {
        [Header("碎片設定")]
        [SerializeField] private ItemData metaShardItemData;
        [SerializeField] private PickupItem2D shardPickupPrefab;
        [SerializeField, Min(0.5f)] private float scatterSpeed = 3.2f;

        private EnemySpawner2D _enemySpawner;
        private Texture2D _fallbackTex;
        private Sprite _fallbackSprite;
        private bool _warnedMissingItemData;

        private void OnEnable()
        {
            _enemySpawner = FindFirstObjectByType<EnemySpawner2D>();
            if (_enemySpawner != null)
            {
                _enemySpawner.OnAnyEnemyDied += HandleAnyEnemyDied;
            }
        }

        private void OnDisable()
        {
            if (_enemySpawner != null)
            {
                _enemySpawner.OnAnyEnemyDied -= HandleAnyEnemyDied;
            }
        }

        private void OnDestroy()
        {
            if (_fallbackSprite != null) Destroy(_fallbackSprite);
            if (_fallbackTex != null) Destroy(_fallbackTex);
        }

        private void HandleAnyEnemyDied(Vector3 deathPos, int totalShards)
        {
            if (totalShards <= 0) return;

            if (metaShardItemData == null)
            {
                if (!_warnedMissingItemData)
                {
                    Debug.LogWarning("[ShardDropper2D] 尚未指定 MetaShard ItemData，無法掉落碎片。");
                    _warnedMissingItemData = true;
                }
                return;
            }

            // 較大數量拆成 2~3 顆散開掉落，總和精確等於 totalShards
            int orbCount = totalShards >= 6 ? 3 : (totalShards >= 2 ? 2 : 1);
            int baseAmount = totalShards / orbCount;
            int remainder = totalShards % orbCount;

            float baseAngle = UnityEngine.Random.Range(0f, 360f);
            float angleStep = 360f / orbCount;

            for (int i = 0; i < orbCount; i++)
            {
                int qty = baseAmount + (i < remainder ? 1 : 0);
                float angleRad = (baseAngle + i * angleStep + UnityEngine.Random.Range(-22f, 22f)) * Mathf.Deg2Rad;
                Vector2 scatterDir = new Vector2(Mathf.Cos(angleRad), Mathf.Sin(angleRad));

                PickupItem2D pickup = SpawnShardPickup(deathPos);
                pickup.Initialize(metaShardItemData, qty, true, scatterDir * scatterSpeed);
            }
        }

        private PickupItem2D SpawnShardPickup(Vector3 worldPos)
        {
            if (shardPickupPrefab != null)
            {
                return Instantiate(shardPickupPrefab, worldPos, Quaternion.Euler(0f, 0f, 45f));
            }

            EnsureFallbackSprite();
            var go = new GameObject("MetaShard_Drop");
            go.transform.position = worldPos;
            go.transform.rotation = Quaternion.Euler(0f, 0f, 45f);
            go.transform.localScale = new Vector3(0.32f, 0.32f, 1f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = _fallbackSprite;
            sr.color = metaShardItemData != null ? metaShardItemData.tint : new Color(0.702f, 0.533f, 1.000f, 1f);
            sr.sortingOrder = 5;

            return go.AddComponent<PickupItem2D>();
        }

        private void EnsureFallbackSprite()
        {
            if (_fallbackSprite != null && _fallbackTex != null) return;

            _fallbackTex = new Texture2D(1, 1, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                hideFlags = HideFlags.HideAndDontSave
            };
            _fallbackTex.SetPixel(0, 0, Color.white);
            _fallbackTex.Apply();

            _fallbackSprite = Sprite.Create(_fallbackTex, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);
            _fallbackSprite.hideFlags = HideFlags.HideAndDontSave;
        }
    }
}