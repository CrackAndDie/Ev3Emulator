using Ev3LowLevelLib;
using Hypocrite.Core.Container;

namespace Ev3Emulator.Entities
{
	public class SoundHandler
	{
		public void Init()
		{
			Ev3Entity.InitSound(SoundOutput.PlayTone, SoundOutput.IsPlaying, SoundOutput.Play);
		}

		[Injection]
		public Ev3Entity Ev3Entity { get; set; }
	}
}
