using FSO.LotView.Components;
using System.IO;

namespace FSO.SimAntics.NetPlay.Model.Commands
{
    internal class VMNetPlatformerEventCmd : VMNetCommandBodyAbstract
    {
        public int EventType;
        public uint EventValue;

        public override bool Execute(VM vm, VMAvatar caller)
        {
            // Tell the platformer component about this sim's platformer instance.
            if (caller == null || caller.WorldUI == null || !(caller.WorldUI is AvatarComponent)) return false;

            if (caller.PersistID != vm.MyUID)
            {
                vm.Context.Blueprint.Platformer?.PlaySound((AvatarComponent)caller.WorldUI, EventValue);
            }

            return true;
        }

        #region VMSerializable Members

        public override void SerializeInto(BinaryWriter writer)
        {
            base.SerializeInto(writer);

            writer.Write(EventType);
            writer.Write(EventValue);
        }

        public override void Deserialize(BinaryReader reader)
        {
            base.Deserialize(reader);

            EventType = reader.ReadInt32();
            EventValue = reader.ReadUInt32();
        }

        #endregion
    }
}
