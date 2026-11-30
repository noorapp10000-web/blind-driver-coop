using UnityEngine;

namespace BlindDriver.Game
{
    // Deterministic arcade car. No PhysX: heading + speed kinematics.
    public class CarSim
    {
        public Vector3 pos;
        public float heading;      // degrees, 0 = +Z
        public float speed;        // m/s, signed (reverse allowed, slow)
        public int damage;         // 0..100, 100 = wrecked (stop 2s)
        public float wreckTimer;
        public float steerMul = 1f, brakeMul = 1f, vmaxBonus = 0f;

        const float ACCEL = 9f, BRAKE = 16f, DRAG = 0.35f, ROLL = 1.2f;
        const float VMAX = 27f, VREV = -6f, STEER_DEG = 95f;

        public void Reset(Vector3 p, float h)
        {
            pos = p; heading = h; speed = 0; damage = 0; wreckTimer = 0;
        }

        // th, br, steer (-1..1) inputs; dt seconds. Returns true while wrecked (no control).
        public bool Step(float th, float br, float steer, float dt)
        {
            if (wreckTimer > 0)
            {
                wreckTimer -= dt;
                speed = Mathf.MoveTowards(speed, 0, BRAKE * dt);
                pos += Forward() * speed * dt;
                return true;
            }
            speed += th * ACCEL * dt;
            speed -= br * BRAKE * brakeMul * dt * Mathf.Sign(speed >= 0 ? 1 : -1) * (Mathf.Abs(speed) > 0.1f ? 1 : 0);
            speed -= speed * DRAG * dt + Mathf.Sign(speed) * ROLL * dt;
            speed = Mathf.Clamp(speed, VREV, VMAX * (1f - damage * 0.004f) + vmaxBonus);

            float grip = Mathf.Clamp01(Mathf.Abs(speed) / 6f);
            float dh = steer * steerMul * STEER_DEG * grip * dt * Mathf.Sign(speed >= 0 ? 1 : -1);
            heading += dh;
            pos += Forward() * speed * dt;
            return false;
        }

        public Vector3 Forward()
        {
            float r = heading * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(r), 0, Mathf.Cos(r));
        }

        public void Crash(float howHard)
        {
            damage = Mathf.Min(100, damage + Mathf.RoundToInt(howHard));
            speed *= 0.25f;
            if (damage >= 100) { wreckTimer = 2.5f; damage = 55; }
        }
    }
}
