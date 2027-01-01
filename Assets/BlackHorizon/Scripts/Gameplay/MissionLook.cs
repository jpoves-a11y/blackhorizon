using System;
using BlackHorizon.FlightPhysics;
using BlackHorizon.Story;

namespace BlackHorizon.Gameplay
{
    /// <summary>What the player sees of a flight of the story.</summary>
    public enum MissionSight
    {
        /// <summary>The view they fly with.</summary>
        Flight,
        /// <summary>The camera is somewhere else for a moment. The aircraft flies on by itself meanwhile, and nobody does it any harm.</summary>
        Film,
        /// <summary>A photograph: nothing moves until it has been looked at.</summary>
        Photo,
    }

    // From the cockpit one does not see everything that matters. So the camera leaves the aircraft for as long as a few lines take.
    public sealed partial class Mission
    {
        private const string You = "you";
        private const double UsualView = 44;
        /// <summary>A wait for so many seconds does not hide what comes behind it: the place for the camera gets ready early enough.</summary>
        private const double Soon = 12;

        /// <summary>The course of lines that has the view, or nothing.</summary>
        private Course _looking;
        private bool _photo;
        /// <summary>Whom the camera flies along with: somebody of the cast, the player, or nobody.</summary>
        private string _along;
        private Vec3d _offset;
        private static readonly Predicate<Step> Ending = Ends;

        public MissionSight Sight => _looking == null ? MissionSight.Flight : _photo ? MissionSight.Photo : MissionSight.Film;

        // look VIEW | look photo VIEW | look along somebody|you ahead,right,up [degrees] [light] | look back
        private void Look(Course course, string[] words, string at)
        {
            if (words.Length == 0 || words[0] == "back")
            {
                LookBack();
                return;
            }

            bool photo = words[0] == "photo";
            _along = words[0] == "along" && words.Length > 2 ? words[1] : null;
            if (_along != null)
            {
                _offset = Offset(words, 2);
                if (!Carry(out Vec3d from, out Vec3d to))
                {
                    throw new FormatException($"{at}: there is nobody called \"{_along}\" to fly along with");
                }

                _session.Show(from, to, Number(words, 3, UsualView), 0, Number(words, 4, 1));
            }
            else
            {
                string name = photo && words.Length > 1 ? words[1] : words[0];
                Shot shot = _teller.Play.View(name) ?? throw new FormatException($"{at}: there is no view \"{name}\"");
                _session.Show(Place(shot.From), Place(shot.At), shot.Fov, photo ? 0 : shot.Drift, shot.Light);
            }

            _looking = course;
            _photo = photo;
            Revision++;
        }

        /// <summary>Back to the flight.</summary>
        private void LookBack()
        {
            if (_looking != null)
            {
                _looking = null;
                _session.ShowFlight();
                Revision++;
            }
        }

        // Only the lines that go with the picture go on. Whatever else there is waits until the player flies again, and so does the clock.
        private void GoOnLooking(double real)
        {
            Speak(real);
            Advance(_looking, real);
            if (_looking != null && _looking.over)
            {
                LookBack();
            }

            if (_looking != null && _along != null && Carry(out Vec3d from, out Vec3d to))
            {
                _session.Camera.Carry(from, to);
            }
        }

        // Ahead, right and up of somebody, whichever way they fly, and looking at them.
        private bool Carry(out Vec3d from, out Vec3d to)
        {
            double heading;
            if (_along == You)
            {
                Company you = Company();
                to = you.position;
                heading = you.heading;
            }
            else
            {
                int index = Cast.Find(_along);
                to = index < 0 ? Vec3d.Zero : Cast[index].position;
                heading = index < 0 ? 0 : Cast[index].heading;
                if (index < 0)
                {
                    from = to;
                    return false;
                }
            }

            double c = Math.Cos(heading), s = Math.Sin(heading);
            from = to + new Vec3d(c * _offset.x - s * _offset.y, s * _offset.x + c * _offset.y, -_offset.z);
            return true;
        }

        private static Vec3d Place(double[] eastNorthUp) => new Vec3d(eastNorthUp[1], eastNorthUp[0], -eastNorthUp[2]);

        /// <summary>
        /// Where the camera will go as soon as what the flight waits for has happened, so that ground and trees can get ready there. False when
        /// it stays with the player.
        /// </summary>
        internal bool LooksSoon(out Vec3d place)
        {
            place = Vec3d.Zero;
            if (State != MissionState.Flying || _looking != null)
            {
                return false;
            }

            string[] words = _teller.Ahead(_main.strand, StepKind.Look, Ending)?.Words;
            if (words == null || words.Length == 0)
            {
                return false;
            }

            Shot shot = _teller.Play.View(words[words.Length - 1]);
            if (shot != null)
            {
                place = Place(shot.From);
                return true;
            }

            int index = words[0] == "along" && words.Length > 1 ? Cast.Find(words[1]) : -1;
            if (index >= 0)
            {
                place = Cast[index].position;
            }

            return index >= 0;
        }

        // Behind this the story goes on nobody knows when.
        private static bool Ends(Step step)
        {
            return step.Kind == StepKind.Choice || step.Kind == StepKind.Meet || step.Kind == StepKind.Fail
                || step.Kind == StepKind.Do && step.Words[0] == "wait" && (step.Words.Length != 2 || Number(step.Words, 1, 2 * Soon) > Soon);
        }
    }
}
