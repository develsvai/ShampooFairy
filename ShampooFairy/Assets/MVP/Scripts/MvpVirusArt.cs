using System.Collections.Generic;
using UnityEngine;
namespace ShampooFairy.Mvp
{
    public sealed partial class MvpHud
    {
        // Pixel crops supplied by v28 furniture-direction-data.js; front, back, left, right.
        private static readonly Dictionary<string, Rect[]> FurnitureCrops = new()
        {
            { "arcade_cabinet", new[] { new Rect(117, 8, 391, 582), new Rect(747, 9, 389, 581), new Rect(177, 650, 278, 573), new Rect(799, 650, 277, 573) } },
            { "armchair", new[] { new Rect(72, 18, 486, 580), new Rect(704, 31, 465, 567), new Rect(67, 641, 489, 564), new Rect(704, 644, 488, 561) } },
            { "bathroom_vanity", new[] { new Rect(65, 17, 530, 562), new Rect(710, 17, 534, 562), new Rect(160, 613, 385, 546), new Rect(766, 613, 386, 546) } },
            { "bathtub", new[] { new Rect(31, 41, 706, 439), new Rect(804, 39, 698, 433), new Rect(44, 546, 669, 435), new Rect(816, 546, 677, 435) } },
            { "bed", new[] { new Rect(205, 22, 315, 499), new Rect(893, 101, 379, 418), new Rect(76, 618, 550, 423), new Rect(815, 618, 558, 422) } },
            { "bench", new[] { new Rect(99, 15, 668, 416), new Rect(1028, 15, 600, 405), new Rect(278, 452, 330, 420), new Rect(1166, 453, 330, 419) } },
            { "bookshelf", new[] { new Rect(29, 30, 568, 555), new Rect(647, 34, 574, 550), new Rect(168, 651, 297, 573), new Rect(777, 651, 309, 573) } },
            { "chair", new[] { new Rect(109, 15, 408, 596), new Rect(735, 17, 410, 590), new Rect(120, 644, 389, 589), new Rect(742, 646, 391, 587) } },
            { "crate", new[] { new Rect(64, 58, 522, 506), new Rect(680, 59, 511, 502), new Rect(83, 652, 483, 537), new Rect(696, 650, 484, 538) } },
            { "desk", new[] { new Rect(25, 52, 716, 427), new Rect(792, 58, 719, 420), new Rect(199, 544, 387, 446), new Rect(948, 544, 388, 444) } },
            { "dining_table", new[] { new Rect(56, 25, 642, 472), new Rect(830, 30, 641, 423), new Rect(55, 573, 642, 421), new Rect(834, 573, 645, 424) } },
            { "floor_lamp", new[] { new Rect(186, 11, 260, 565), new Rect(815, 14, 260, 560), new Rect(191, 632, 254, 586), new Rect(817, 634, 253, 585) } },
            { "fridge", new[] { new Rect(121, 23, 398, 537), new Rect(735, 23, 396, 537), new Rect(145, 632, 340, 575), new Rect(760, 632, 357, 575) } },
            { "kitchen_counter", new[] { new Rect(65, 22, 758, 401), new Rect(949, 22, 757, 401), new Rect(282, 461, 330, 407), new Rect(1159, 460, 330, 408) } },
            { "nightstand", new[] { new Rect(37, 31, 547, 565), new Rect(668, 38, 549, 557), new Rect(64, 662, 481, 557), new Rect(712, 660, 478, 559) } },
            { "sofa", new[] { new Rect(67, 24, 634, 458), new Rect(834, 24, 636, 458), new Rect(192, 537, 398, 464), new Rect(942, 539, 401, 459) } },
            { "wardrobe", new[] { new Rect(131, 15, 366, 545), new Rect(763, 16, 366, 544), new Rect(197, 639, 248, 573), new Rect(818, 638, 249, 574) } },
        };
        private static Rect VirusFurnitureCrop(string name, int direction) => FurnitureCrops[name][direction];
    }
}
