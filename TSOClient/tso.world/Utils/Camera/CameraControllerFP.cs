using FSO.Common;
using FSO.Common.Rendering.Framework.Model;
using FSO.LotView.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace FSO.LotView.Utils.Camera
{
    public class CameraControllerFP : CameraController3D
    {
        public Vector3 FPCamVelocity;
        public float FPCamHeight;
        public bool LastFP;
        public float SavedYRot;
        public bool FixedCam;
        public bool CaptureMouse;
        private bool FollowTerrain = true;

        private GraphicsDevice GD;

        public CameraControllerFP(GraphicsDevice gd, WorldState state) : base(gd, state)
        {
            GD = gd;
        }

        public override void InvalidateCamera(WorldState state)
        {
            var baseHeight = FollowTerrain ? CamHeight + 3 : 3;

            Camera.Position = new Vector3(state.CenterTile.X * WorldSpace.WorldUnitsPerTile, baseHeight + FPCamHeight, state.CenterTile.Y * WorldSpace.WorldUnitsPerTile);

            var mat = Matrix.CreateRotationZ((_RotationY - (float)Math.PI / 2) * 0.99f) * Matrix.CreateRotationY(_RotationX);
            Camera.Target = Camera.Position + Vector3.Transform(new Vector3(-10, 0, 0), mat);
        }

        private void SetFPCamHeightClamped(float terrainHeight, float value)
        {
            if (FollowTerrain)
            {
                FPCamHeight = Math.Max((terrainHeight - CamHeight) - 2, value);
            }
            else
            {
                FPCamHeight = Math.Max(terrainHeight - 2, value);
            }
        }

        private bool LastPressedFPToggle;

        private void ApplyControllerMovement(World world, float terrainHeight, float power)
        {
            var gamepad = GamePad.GetState(0);
            bool fpToggle = false;
            if (gamepad.IsConnected && !PlatformerComponent.Allowed)
            {
                var leftStick = gamepad.ThumbSticks.Left;
                var rightStick = gamepad.ThumbSticks.Right;

                //if (leftStick.Length() > 0.1f)
                {
                    world.Scroll(leftStick * new Vector2(1, -1) * power * 0.2f);
                }

                //if (rightStick.Length() > 0.1f)
                {
                    RotationX -= rightStick.X * power * 0.05f;
                    RotationY -= rightStick.Y * power * 0.05f;
                }

                float heightVel = 0;

                //if (gamepad.Triggers.Right > 0.03f)
                {
                    heightVel += gamepad.Triggers.Right * 0.5f;
                }

                //if (gamepad.Triggers.Left > 0.03f)
                {
                    heightVel -= gamepad.Triggers.Left * 0.5f;
                }

                fpToggle = gamepad.Buttons.LeftShoulder == ButtonState.Pressed;
                if (fpToggle && !LastPressedFPToggle)
                {
                    SetFollowTerrain(!FollowTerrain);
                }

                if (heightVel != 0)
                {
                    SetFPCamHeightClamped(terrainHeight, FPCamHeight + heightVel * power);
                }
            }

            LastPressedFPToggle = fpToggle;
        }

        private void SetFollowTerrain(bool value)
        {
            if (FollowTerrain != value)
            {
                FPCamHeight += value ? -CamHeight : CamHeight;

                FollowTerrain = value;
            }
        }

        public override void Update(UpdateState state, World world)
        {
            float nearPlane = 1f;

            if (Camera.NearPlane != nearPlane)
            {
                Camera.NearPlane = nearPlane;
                Camera.ProjectionDirty();
            }

            if (!CaptureMouse)
            {
                LastFP = false;
            }
            else if (!FixedCam)
            {
                var worldState = world.State;
                var terrainHeight = CorrectCameraHeight(world);
                var hz = FSOEnvironment.RefreshRate;
                var power = 60f / hz;
                if (state.WindowFocused)
                {
                    var mx = (int)worldState.WorldSpace.WorldPxWidth / 2;
                    var my = (int)worldState.WorldSpace.WorldPxHeight / 2;

                    var mpos = state.MouseState.Position;
                    var camera = Camera;
                    if (LastFP && !(mpos.X == 0 && mpos.Y == 0))
                    {
                        RotationX -= ((mpos.X - mx) / 166f) * camera.FOV * power;
                        RotationY += ((mpos.Y - my) / 166f) * camera.FOV * power;
                    }
                    Mouse.SetPosition(mx, my);

                    var speed = (state.KeyboardState.IsKeyDown(Keys.LeftShift)) ? 1.5f : 0.5f;

                    if (camera.FOV < Math.PI * 0.6f)
                        if (state.KeyboardState.IsKeyDown(Keys.Z))
                            camera.FOV += 1f / hz;

                    if (camera.FOV > Math.PI * 0.025f)
                        if (state.KeyboardState.IsKeyDown(Keys.X))
                            camera.FOV -= 1f / hz;

                    if (state.KeyboardState.IsKeyDown(Keys.W))
                        FPCamVelocity.Z -= speed;
                    if (state.KeyboardState.IsKeyDown(Keys.S))
                        FPCamVelocity.Z += speed;
                    if (state.KeyboardState.IsKeyDown(Keys.A))
                        FPCamVelocity.X -= speed;
                    if (state.KeyboardState.IsKeyDown(Keys.D))
                        FPCamVelocity.X += speed;
                    if (state.KeyboardState.IsKeyDown(Keys.Q))
                        FPCamVelocity.Y -= speed;
                    if (state.KeyboardState.IsKeyDown(Keys.E))
                        FPCamVelocity.Y += speed;

                    ApplyControllerMovement(world, terrainHeight, power);

                    LastFP = true;
                }
                else
                {
                    LastFP = false;
                }

                world.Scroll(new Vector2(FPCamVelocity.X / FSOEnvironment.RefreshRate, FPCamVelocity.Z / FSOEnvironment.RefreshRate));
                SetFPCamHeightClamped(terrainHeight, FPCamHeight + (FPCamVelocity.Y * 3) / FSOEnvironment.RefreshRate);

                for (int i = 0; i < FSOEnvironment.RefreshRate / 60; i++)
                    FPCamVelocity *= 0.9f;
            }
        }

        private ICameraController Previous;

        public override ICameraController BeforeActive(ICameraController previous, World world)
        {
            if (previous is CameraController2D)
            {
                //convert to 3d then to fp
                var c3d = new CameraController3D(GD, world.State);
                c3d.InvalidateCamera(world.State);
                c3d.BeforeActive(previous, world);
                previous = c3d;
                /*
                base.SetActive(previous, world);
                previous = this;*/
            }
            return previous;
        }

        public override void OnActive(ICameraController previous, World world)
        {
            if (previous is CameraController3D)
            {
                var c3d = previous as CameraController3D;
                _RotationX = c3d.RotationX;
                _RotationY = c3d.RotationY;
                _Zoom3D = c3d.Zoom3D;
                CamHeight = c3d.CamHeight;
                InvalidateCamera(world.State);
                var relative = ComputeCenterRelative();

                SavedYRot = c3d.RotationY;
                var relNorm = relative;
                relNorm.Normalize();
                var rotY = (float)Math.Acos(Vector3.Dot(new Vector3(0, 1, 0), -relNorm));
                //var rotY = (float)((1 - Math.Cos(_RotationY)) * Math.PI * 0.245f);
                RotationY = rotY;// - (float)Math.PI/2;
                world.State.CenterTile += new Vector2(relative.X / WorldSpace.WorldUnitsPerTile, relative.Z / WorldSpace.WorldUnitsPerTile);
                FPCamHeight = relative.Y;
            }


            if (previous is CameraControllerFP)
            {
                var fp = (CameraControllerFP)previous;
                FPCamVelocity = fp.FPCamVelocity;
                FPCamHeight = fp.FPCamHeight;

                if (previous is CameraControllerDirect direct)
                {
                    if (direct.FirstPersonAvatar != null)
                    {
                        direct.FirstPersonAvatar.Avatar.HideHead = false;
                    }
                }
            }

            LastFP = false;
        }
    }
}
