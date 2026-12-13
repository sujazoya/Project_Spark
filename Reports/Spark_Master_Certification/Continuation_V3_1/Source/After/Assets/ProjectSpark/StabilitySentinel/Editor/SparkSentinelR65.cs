#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Build;
using UnityEditorInternal;
using UnityEditor.Profiling;
using UnityEngine;
using UnityEngine.LowLevel;
using UnityEngine.Profiling;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using ProjectSpark.Gameplay;
using ProjectSpark.GlobalServices.NativeProgression;
using ProjectSpark.GlobalServices.RemoteConfigV1091;
using Object = UnityEngine.Object;

namespace ProjectSpark.Stability.Sentinel.Editor
{
    public sealed class SparkSentinelR65 : EditorWindow
    {
        const ulong GiB=1073741824UL;
        const BindingFlags StaticFlags=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;
        static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
        sealed class Source
        {
            public readonly string path, baseline, hash;
            public Source(string path, string baseline, string candidate = null)
            {
                this.path = path;
                this.baseline = baseline;
                hash = candidate ?? baseline;
            }
        }
        static readonly Source[] Sources={
            new Source(@"Assets\InputSystem_Actions.inputactions","cd5a6308f9bce6ddac2023b5ed185ff6bc36ac09fbfd9680054d367822203812"),
            new Source(@"Assets\My_Assets\_Project_Spark\ElectronicSimulation\Input\SparkInputActions.inputactions","688c96bd80f6fcba92072b4da92933c617237e2c89c6ee52b9d9bbb24379076f"),
            new Source(@"Assets\My_Assets\_Project_Spark\Levels\Level_04\Scripts\SparkHairDryerHeaterElectrical.cs","03f0903446082404f221d077f59e11462f38f53deb224cbcb6471536da99a58a"),
            new Source(@"Assets\My_Assets\_Project_Spark\Levels\Level_04\Scripts\SparkHairDryerMotorElectrical.cs","fdea13a696195da7ab0c0d9c8725f67c32650dce3c0d5653d9bb63d368247514"),
            new Source(@"Assets\My_Assets\_Project_Spark\Prefabs\Levels\Level_110_Layout\Level110\SparkLevel110Process.cs","22cf1e42dd60f5c80f5c407955c44fb2da4eedff9ad2c045192d1c8122f9f793"),
            new Source(@"Assets\My_Assets\_Project_Spark\Prefabs\Levels\Level_94_Layout\Level94\SparkLevel94BoardView.cs","c2f235dc9d441e1d3d2295538eac3fe63b0819f5436410ffb3b76f34bebb0f6a"),
            new Source(@"Assets\My_Assets\_Project_Spark\Prefabs\Levels\Level_95_Layout\Level95\SparkLevel95BoardView.cs","e2d97124d03a20a16f3380038b50e6b13ed168bc421bf6ffc4115500c2dbef92"),
            new Source(@"Assets\My_Assets\_Project_Spark\Prefabs\Levels\Level_96_Layout\Level96\SparkLevel103BoardView.cs","4b82887adb2425ae89afb775ea26da9d5bc72d1980cb505afce1f0c0bab4fd69"),
            new Source(@"Assets\My_Assets\_Project_Spark\Prefabs\Levels\Level_97_Layout\Level97\SparkLevel104BoardView.cs","63ae6a305aa471df0b24c4b4efac18857b949429a2aca4946da7706a8bc870df"),
            new Source(@"Assets\My_Assets\_Project_Spark\Prefabs\Levels\Scripts\Runtime\SparkLevel84ArenaView.cs","35bf5cb7ef77899a957615bdb544a4b2e2721539810756e6c90f0b2700d8f4ab"),
            new Source(@"Assets\My_Assets\_Project_Spark\Prefabs\Levels\Scripts\Runtime\SparkLevel85ArenaView.cs","879e16afe79cf8e4de2506d3909f88d3fb9b0ecf3c01c0d0f6e62aa4f372ce6d"),
            new Source(@"Assets\My_Assets\_Project_Spark\Prefabs\Levels\Scripts\Runtime\SparkLevel86ArenaView.cs","4832ac929496e32e1d476b07b371dcefa2f06698e86fe3209968c134ecf9799d"),
            new Source(@"Assets\My_Assets\_Project_Spark\Prefabs\Levels\Scripts\Runtime\SparkLevel87ArenaView.cs","aaf657351cd59027e78f2d6f5c08dfbbf5d06eea2a4fc18f7ab22f54cbc899b6"),
            new Source(@"Assets\My_Assets\_Project_Spark\Prefabs\Levels\Scripts\Runtime\SparkLevel88ArenaView.cs","6c1c7fb0b7bcb3d574fd54729067f0dee3e61bd112070f8abba3d976401d39fd"),
            new Source(@"Assets\My_Assets\_Project_Spark\Prefabs\Shop\ProjectSpark_ShopRuntime\Runtime\ProjectSparkShopRuntime.cs","cddf2b129dc6c90fc6c0f91fe613760542f91a23a6b3e196c1c27f3d783af648"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\AI\Visual-Teaching-System\Editor\ProjectSparkTutorialHubBuilder.cs","e9ad7a4ca033680c0802ba18051384c4021bbfe8eb656457a6fe7bccfa116bbb"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\AI\Visual-Teaching-System\Editor\SparkAIExplanationBridgeBuilder.cs","020fda20200180e13812b0b8a485d4b46e3dd278bdedb926748911e8fd695e09"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\AI\Visual-Teaching-System\Editor\SparkElectricalTelemetryBuilder.cs","f2be164fb3776484ff7883403edfa0bf4c039effadef28245ad42e50cf0ed585"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\AI\Visual-Teaching-System\Editor\SparkWorkbenchFaultInspectorBuilder.cs","9389182f4297492c99e6d601f4062a093502cad50f0e347f02ba04203d566975"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\AI\Visual-Teaching-System\Runtime\SparkAILearningPanel.cs","bf1be839dd34ce3e8c93c084ec8974df8dc00d16114e96bd00d8debcd02e97a7"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\AI\Visual-Teaching-System\Runtime\SparkWorldAnnotationRenderer.cs","f1627ec0b475cc8d390ea7936f5430b88ce4e3735246f7c30aef642cca1418f0"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Cameras\Editor\SparkGameCameraInstaller.cs","2dcf18bdbbe7ac68edf5102063eb00275188515090f72549c963c44bf16c15a6"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\CapacitorDisplay\Editor\SparkCapacitorDigitalScreenBuilder.cs","b8f500794e0364a4d1bccdbc0271cf564b2f5b58ef97a56f0c079c13ef8368bf"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Circuit\SparkCircuitSystem.cs","a4a6aef0ed6571964a024ae258d7f684c198c785b2dbf7d869298868090a3896"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Components\LCD\Editor\SparkLCDNeonScreenBuilder.cs","bcb55a8145dc5475f60dedc63c6f6a0e87472fd9d7b55c676b0b9e5afc5f3e49"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Components\LCD\SparkLCDMeterInstaller.cs","ccf6842c29e99f36085375bbc8c9cc7e62b90d1f1354c336d28b29b626e70cb3"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Display\Mesurement\HolographicMeasurementAnimation.cs","f52769ecae15f67d3859a11820ed6b40c136a09204efe3f10ebc18e3975aa263"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Electrical\SparkElectricalSolver.cs","a44c5f6d1a9b1425bf71e4b403379f1397f2accabc25bec28206639f2e77d309"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Electrical\SparkSingleWire.cs","30528e8bb7a22d06ba4de232c02bcece3ea44f3b33f770d2854ea853418df9d0"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Electrical\SparkWireContact.cs","b190bf8bfa8f682e9e9158089fe0382bedcb0e4e19e72db92eecb2e59a615915"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Engineering\Components\HolographicComponentManipulator.cs","f7fb5673f789e1414b35be03af67b2448ee10860d4a6549993e2068ad450a89d"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Engineering\Components\SparkBattery.cs","49f88964f307b81e841effa24c51bcf6d4596c2cda2f46bdb1ec3464932dfdb8"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Engineering\Components\SparkCapacitor.cs","e047a3eab9b4b96fefad5d54386286b3c73623bd4d465f37294c1309efa727a1"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Engineering\Components\SparkDevice.cs","d743317149506ca3aa01e0ac9275932571463f9d7081ac17d4e269945e202505"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Engineering\Components\SparkDiode.cs","3fe179cccc33c7a774c9a76df3204da3174b73a45ab6559e5a733266588010de"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Engineering\Components\SparkJackSocket.CS","68f3de1b98873942505cf21f404342ca9daf3254e168612db53feaa84d1aa572"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Engineering\Components\SparkLDR.cs","50f54c901f89c5c670adefce3578c242571e15a9b969c7aeb02a8824c6453185"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Engineering\Components\SparkLED.cs","0ae48fa6956cd50f602cd56ca7afe1e1eeb642f3def135c6de33175f3c7463e5"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Engineering\Components\SparkMotor.cs","287daf4c92374c89e6d4305d45112758ea50661eacaceccf60940fad145934d2"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Engineering\Components\SparkPlug.CS","78379309e3750dfc0680f24e1e0d169178d594c9d39e986640a3a757e59ea093"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Engineering\Components\SparkPowerCable.cs","bbd19710be4a45dcd68b11dd0bc838f320a397ec39776b674e3c1603faab2c12"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Engineering\Components\SparkPowerSupply.cs","8a9d401982e621c5bc213a29d6bd7e8f4518b030cbdd339cdb55ae073564fde0"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Engineering\Components\SparkRelay.cs","7e9ebeb9f22eea3d2166ff754664db4e3efce06394b06d78e0af64ec1072035e"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Engineering\Components\SparkResistor.cs","a989e1298bc1fe22ab9d5e5008019c32c9f92eeefc4d4cca010cc35d2d3a9c9c"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Engineering\Components\SparkSwitch.cs","b37ab6ff3f3df2b4af5d585a89f3199d82097e63a74bdd897237c7308304405a"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Engineering\Components\SparkSwitchIndex.cs","35eaf270bb7d608175bf69200940a9901ac38cd695d6276dcfecc22cc39cc02c"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Engineering\Components\SparkTemporaryElectricalObject.cs","c266ffa9db9ff1ae944890972f1c944dee6a80e45715ffcf4c31f5b6995077fd"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Engineering\Components\SparkTransistor.cs","905731e984bd1bec6da9af86947477586a13ee3e31438a798a10964d9101ddc1"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Engineering\Components\SparkVoltageSource.cs","ef317f0d1bc00b2c4e986d5ae9ab7eabd312764a41c50f551e62c531e87d8295"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Engineering\SparkElectricalComponent.cs","d1496b863688bf19928388f24f7b5608e17edc3f58811052373f46ac398959a4"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Engineering\SparkTerminal.cs","a6b5fbc9060b221de37c963bac72bb8d63f4332f3f70f339f241bd5cd15ecad2"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Gameplay\Level Voltage Monitor\Editor\SparkLevelVoltageMonitorEditor.cs","9b6aca64fe4013cfcce4288ab6296a50cf8247ea82dcc18cb991a483bcf3aa03"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Gameplay\Level Voltage Monitor\SparkVoltageLiveCards.cs","6e92a0fcd9f122eb7c5e15a56ffd0221b1786a38d4ef884b63a70f4167cb2815"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Gameplay\Shelf\SparkShelfPointerInteractor.cs","482a32618d1a946057de49dd93050e5615ba27ff63998959854d4ca621866fc1"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Gameplay\SparkBenchPointer.cs","eb921b964ee2cfc0572a297c9f6cb612de973ea5db1f6b38341ea2dfea876547"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Gameplay\SparkLevelEvaluator.cs","6a571d82c61209a7d72c0d55cbebd6a2cb98e58f643160029381076c87ef8f01"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\HolographicObjectController.cs","d0e8610e0b473612d5e4c5bd7a7326b66198d9318e447260863e4732b7a10f31"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Levels\LevelGamePlayManager.cs","2ac0ed01bf30e6a14a480409a4848953d60aa866c5343b8b2cf19e9a6b53181c"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Levels\SparkLevelProgression.cs","2cd01033f35a6cadd307feda061d6f9ed66da59889a3eb58e612f284009b915d"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Measurement\Circular_Measure\HolographicCircularFeature.cs","a0292bb7d61e64b3af1c058459ada67511eb912cc86a83cfd3b88c563ff0aaf8"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Measurement\Circular_Measure\HolographicCircularFeatureRegistry.cs","831c234b7344178889a51514a73cb349fb5cf8b7e0d33b078958a60fd28265e2"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Measurement\Circular_Measure\HolographicCircularFeatureResult.cs","6fde107c302a50cb6f7a519d4f7a4490a974692c01d828285d831f013628475b"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Measurement\Circular_Measure\HolographicCircularFeatureService.cs","d92eae500c25efb01cdebe43df82b006dbf1c5d4de5abf3ef63558d2d09f71ed"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Measurement\Circular_Measure\HolographicCircularFeatureType.cs","36cce62692f40f841a0643cb4489e79dd3efc5371c12b32631a11abf7c16e4f6"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Measurement\Circular_Measure\HolographicCircularMeasurementCapabilities.cs","a705cf9de4790c14690217c31e4c9e79f254546d1fe7236abd2af0ab7a0c3b5c"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Measurement\Component\HolographicComponentCallout.cs","acab894da3f2b2e3462e48020f6326a75d22c663715261e00d70a0ae87655c97"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Measurement\Component\HolographicComponentData.cs","06bac5278a8a3a3a32313c40dd49ee5daa61816ac3ec41e4dac2664928dc3352"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Measurement\Component\HolographicComponentHUD.cs","2ea222aeeeb0b031f2e7bf5882a0dc5f0b141566bfcddd3451c7af14a711e3bd"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Measurement\Component\HolographicComponentVisual.cs","ed809d99ef974a709005db861f1e3b4479401d80f30e75f53d90948e3770ed7a"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Measurement\Database-History\HolographicMeasurementRecord.cs","0e5eca10354c26eb432b775d10db06e134c61b6ea15fe824fd45b96cd3d500f6"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Measurement\Database-History\HolographicMeasurementState.cs","38f37b0806a87d5ca0dd539b63a86bc088ae7202e37e62348f3880f7f523fda0"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Measurement\Holographic Object Viewer\HolographicDimensionVisual.cs","7b7deb87b031fde501efe32f312682f1fd91ed045ff8ee0f93a6ca3485c31048"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Measurement\Holographic Object Viewer\HolographicExplodedView.cs","dcd53f5dadb9a9152945e3a3726d7fca27a2e895ef4c52671f602a2fe01f8852"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Measurement\Holographic Object Viewer\HolographicObjectInteraction.cs","ae5fa147eb7ca76faef7e38f63b24421be4059d53f3db83e41145adfd179c18e"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Measurement\Holographic Object Viewer\HolographicObjectVisualState.cs","fc00f3efbb71fe3e7541d0ef8e9c90bd9a746eb3ecfb2bd5f0fe821b046514bb"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Measurement\Holographic Object Viewer\HolographicSectionController.cs","d3cfa4fecf7ec8951397c83eb35523b79cde3499e616bd575f1f84d14ff97727"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Measurement\Holographic Object Viewer\HolographicSectionInput.cs","3fbb5833423ae0d486f8c6515530165a57dafa70a0ae8fe0b8d1ca0bb96996ce"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Measurement\Holographic Object Viewer\HolographicViewerCamera.cs","96ec8fe1af90bb764556477d078c158409cf5ad58bb16473a70448fcb022972e"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Measurement\Holographic Object Viewer\HolographicViewerUI.cs","0f42838573232b0b90213d00af10124630fe133c153d4ab32555411982da5d2a"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Measurement\Holographic Object Viewer\HolographicWireframe.cs","6db424e4fab1efd813907892550221c7ac38f9e4e7033decf1141661434bf526"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Measurement\Holographic Object Viewer\SparkRotationGizmo.cs","d17ad5d4839cc3b28b2e8cb98c048f7c84454771e0def0604b96debee2b9212d"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Measurement\Inspection\HolographicInspectionHUD.cs","3823a7c866bc6db586fc9b3bf1b5700620bbccf6168474e52d9136d60f2fc7f5"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Measurement\Inspection\HolographicInspectionInput.cs","ad44ad67404509f388bb50260026cd9cebf7d79d6756dbf8339a5021745f3fb7"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Measurement\Inspection\HolographicInspectionMode.cs","f6b83be8330fdc6e7fca906024ecb01613f863b81c49ca4c0dce248ac1372d99"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Measurement\Measurement\HolographicMeasurementController.cs","4db451cdb477bcccbdcd7a2077939b58bb465eb4f5f7d7045e689fa6d6eab53a"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Measurement\Measurement\HolographicMeasurementInput.cs","25ee966e82cf566117b68ddd5b7bbe54eb7bb6c2098785641443e53f37b6123b"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Measurement\Measurement\HolographicMeasurementType.cs","2e7252ef410f2aab04b9ece22806d089439640216c4ccb53a2ef9271f8b86253"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Measurement\Measurement\HolographicViewerMouseInput.cs","a3e039093f3ea1b633b7f66b567c9c95e2a26b37f18429c8d12fae5ed319e615"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Measurement\Multi Meter\SparkMultimeter.cs","332a73f713c63504bafcd909626f347e8b4bc620402300b242250f3c3c433bd9"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Measurement\Multi Meter\SparkMultimeterAnimation.cs","c8a9ce2cae9af7e83dd592fbb84fb36c07fb98147ac3fd22299195a9fdc943c4"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Measurement\Multi Meter\SparkMultimeterButtons.cs","cf265e8a84e2fcad00e34c816fb59fc6bd9ccecf6ee2755ddf8338909147f189"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Measurement\Multi Meter\SparkMultimeterDisplay.cs","1b67538a3db8acf67195b8d33558a30d88d7369c5931a32cc93e0c9e6da5046c"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Measurement\Multi Meter\SparkMultimeterElectricalComponent.cs","c21c186c840f673828cb78cabb2217dba40ce562ad2eadabf2c7bb5da3d03395"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Measurement\Multi Meter\SparkMultimeterProbe.cs","f9066738bd679b2e35fce0100edbc5a00f1620fbe957ea2b6eca5db9d762df2c"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Measurement\Snap\HolographicSnapController.cs","0a8cf1ce1ffe058224c07c24f4926d84fe3b7e8ca638ef43a6de76990bb94e27"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Measurement\Snap\HolographicSnapGeometry.cs","3449155d8b446d7e7332ffafbf918e2fd436f7621324176790bb0d0fb39909cc"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Measurement\Snap\HolographicSnapInteractor.cs","c3a7e66cabc742a5c746ac098f8f7d34b4ef8585f2a62f73c2e2cb77e597f9f9"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Measurement\Snap\HolographicSnapMarker.cs","9e1cb3fe45e15d775dae83fa76bfcbf0c833e9a9e6992f9df023778355040499"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Measurement\Snap\HolographicSnapResult.cs","45b8c7ec99cb380f0e4a664d5ebe990467aab9ae0919bf086b7e976e034860f0"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Measurement\Snap\HolographicSnapSettings.cs","1531cd3bc8692eb8db18934db6d6ab6405e93ce0cf3d241e18f19bb45c93e3bc"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Measurement\Snap\HolographicSnapTest.cs","8b8be2958b46cedc589fb03f9e048eb13a1fa6a7b3ea7c5422ab615b92c3074c"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Measurement\Snap\HolographicSnapType.cs","a062d30a9f26c9d7cba14e74dc37afd9c20dcdf321792c4ba8248952e29eb76e"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Measurement\SparkMeasurementSystem.cs","29f55ac0ea30961f154f407f3617ac66c342e5a8f1407252fa72fa49f244fda0"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Measurement\SparkSmartObjectMover.cs","1514fa5291bd67f4526f185f5d2ba81c7bb87c917afd4b3afbeca011df29a49c"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Sell Buy System\Editor\ProjectSparkInventoryBuilder.cs","dd73e76b555ab9e6528714a12d0ec35ebcb61edc5ce83fddf544f1621ef8e684"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Sell Buy System\Editor\ProjectSparkShopPanelBuilder.cs","ccaf6bc6045745ff4501fa38258d8732226f17d6cb7e4c0c1eb2fb3a3a422dbe"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Tools\SparkSelectionController.cs","765e5454f8b4e95a122a11bccee48f4811f279ee8004e8e3304b111d17adbb78"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\UI Builder\Editor\SparkVerticalWireControllerEditor.cs","2452c650888f89221ffac0743d0b2e17cd42b14715934b9579a8bffd37bcbb26"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\SparkCurvedText\Editor\SparkPremiumComponentLabelCreator.cs","c0921735924b44f6f6e8a4d20d58477e2386e1e3e57de98b30fb657c7646204e"),
            new Source(@"Assets\ProjectSpark-UI System\UI\Animation\UIAnimator\Editor\UIAnimationWindow.cs","6735a28dd500e30d214cc4d33cc3d77b740391c00e8f2201fd4112925ef7a6ad"),
            new Source(@"Assets\ProjectSpark-UI System\UI\Animation\UIAnimator\UIAnimationWindow.cs","1ebfdac7cb1ad27587a8e81b0504f3514072b1f5cbbfffd748db5a7472bfb92d"),
            new Source(@"Assets\ProjectSpark-UI System\UI\Animation\UIAnimator\UIAnimator.cs","79811b76d0fdcd505e5079ac8fff922690c6a893c81cd06d3156fe64a626e7e0"),
            new Source(@"Assets\ProjectSpark-UI System\UI\Core\UIInputRouter.cs","990b7fe0eeceb7fd9f9a359f624ae1dbb6b56d63a8bc880f1e06c198044f602d"),
            new Source(@"Assets\ProjectSpark-UI System\UI\Theme\AAAUI\Runtime\Core\Rendering\HolographicVFX.cs","92ebb4dad9a89480f2ae6f01f4fa6c7baa751ed15426a75d83e228c2de2ed685"),
            new Source(@"Assets\ProjectSpark-UI System\UI\Theme\VFX\HolographicScanner\Scripts\Runtime\Core\HolographicScannerController.cs","9938eadec5afe877198581e47192309989160868ca8859ab59a854f3413aa418"),
            new Source(@"Assets\ProjectSpark\AAAArchitecture\Runtime\SparkAAALevelCard.cs","8c06301ab6a5276baf0699cb2be4f2542cd784ce8b6612b9fe0ee0b1bdf96daf"),
            new Source(@"Assets\ProjectSpark\AAAArchitecture\Runtime\SparkLivePreview.cs","508fa34c2df3f46248cd53ab55e09d587924ef1d7eae5560c21691938c5b9c3f"),
            new Source(@"Assets\ProjectSpark\CinematicOmega\Editor\OmegaWindow.cs","ab3a43885e3e1b7f2a31a81b97452ae80390cde3a7580adaab74acfe2e2460ef"),
            new Source(@"Assets\ProjectSpark\GlobalServices\AdvertisingV107\Editor\SparkAdvertisingV107Window.cs","43779672e16cced92bbde13683e0c37e28b7e290e73b6e30662df916f7a604d6"),
            new Source(@"Assets\ProjectSpark\GlobalServices\AdvertisingV107\Runtime\AdvertisingV107Core.cs","d80585652558727c5c87e82908b2b3df2afd8f5ed92a54370fc663f487693c8f"),
            new Source(@"Assets\ProjectSpark\GlobalServices\AdvertisingV107\Runtime\SparkAdsV107Probe.cs","9bf0ff6591e24546b822e9fd6996ee8887117dd9406c5987310576fdf7e4ecf4"),
            new Source(@"Assets\ProjectSpark\GlobalServices\CertificationV1012\Editor\SparkCertificationV1012Window.cs","f0784d286a417d6942e64e742260d6631288afd80e4a1d49e772d5546c03cdc6"),
            new Source(@"Assets\ProjectSpark\GlobalServices\GuardianV105\Runtime\GuardianV105Policy.cs","553450c7a91b1b4c6e4613399190a7e102cfe52d40b55248f0ab8174f184e2f6"),
            new Source(@"Assets\ProjectSpark\GlobalServices\HealthV1081\Editor\SparkHealthV1081Window.cs","6603abe17a7d190e3bd7e50e9b1ff9cf9bbf0724e00bec0e4201ade8a0c34966"),
            new Source(@"Assets\ProjectSpark\GlobalServices\HealthV1081\Runtime\HealthV1081Core.cs","43b22a06ecc86c98d39f2f7c8fe14c40367d08b8daefec49e23a6ec5eaf1b4b1"),
            new Source(@"Assets\ProjectSpark\GlobalServices\HealthV1081\Runtime\SparkHealthV1081Observer.cs","48909458eb01a3035410fbf729426bdfe7ef1b9908aaf53a3d47bf94c0e00ea4"),
            new Source(@"Assets\ProjectSpark\GlobalServices\HealthV108\Editor\SparkHealthV108Window.cs","a10e58026e5194d496fd6e0de64d0e365ab053a44ddfa415c6b99110e8491b01"),
            new Source(@"Assets\ProjectSpark\GlobalServices\HealthV108\Runtime\HealthV108Core.cs","953b19fc74f60b66a884908f796becdebd7f318b022eaa2803cc1222c7bf7c5a"),
            new Source(@"Assets\ProjectSpark\GlobalServices\HealthV108\Runtime\SparkHealthV108Monitor.cs","ed5b5c4080c875492b12ca81dec24c73a7c38446f71758f190c8ad41fe712180"),
            new Source(@"Assets\ProjectSpark\GlobalServices\MasterHandlerV1010\Editor\MasterV1010Rules.cs","d8fa6704d87514b48051d083e92dcafb2fd09266410c3acef2c03e502c6f085c"),
            new Source(@"Assets\ProjectSpark\GlobalServices\MasterHandlerV1010\Editor\SparkMasterV1010Window.cs","b7be59143bad76aa174c914e9a8292f9ce02d17f212d14963fc76642399fdad3"),
            new Source(@"Assets\ProjectSpark\GlobalServices\NativeProgression\Runtime\SparkNativeCampaignMap.cs","9c01de828669bca83bf406e6aa2e854445306428febb262d61a78e4a92aa5454"),
            new Source(@"Assets\ProjectSpark\GlobalServices\NativeProgressionV103\Runtime\SparkProgressionV103Ledger.cs","f6f21b448913b7e14566db4b53576efcc9da8c317a1702f3d8a4929ac64314d8"),
            new Source(@"Assets\ProjectSpark\GlobalServices\NativeProgressionV103\Runtime\SparkProgressionV103Observer.cs","2f68524d9778032f1ba2e1c0044baeac8d1d04b4997ac054098eedfb8e5465d6"),
            new Source(@"Assets\ProjectSpark\GlobalServices\RemoteConfigV1091\Editor\RemoteV1091Signed.cs","e5ecad140461a05826537c11dc801ab3f4267d10ffd983d3caba534f98e526a0"),
            new Source(@"Assets\ProjectSpark\GlobalServices\RemoteConfigV1091\Editor\SparkRemoteV1091Window.cs","f30e4b2731ec9e656c032cace16639f967bec008c1c33656a0d09cf2dd472ab1"),
            new Source(@"Assets\ProjectSpark\GlobalServices\RemoteConfigV109\Editor\SparkRemoteV109Window.cs","f50b2a62c3eec5bee6ec98abed0bf04a9ef08f6fdd6f5d225709c8df4b7971ae"),
            new Source(@"Assets\ProjectSpark\GlobalServices\RemoteConfigV109\Runtime\RemoteV109Core.cs","f87a6102624adee5210907b7bbd444b38a8eb706e4b83a3a82d7dffce967cb57"),
            new Source(@"Assets\ProjectSpark\GlobalServices\RemoteConfigV109\Runtime\RemoteV109Store.cs","1cb00c56b9e0e83aa9445568c3a7d92ade4672dc56afea559e6567498eed7c3f"),
            new Source(@"Assets\ProjectSpark\GlobalServices\Runtime\SparkGlobalServicesManager.cs","86fec8bb8e03eac7fd4653252e5536c3439d314e68e383a01bc55559d60a4e34"),
            new Source(@"Assets\ProjectSpark\GlobalServices\Runtime\SparkGlobalServicesSettings.cs","32e4ef93d849a8eae261a26a8103f4cfeb99283c10deeef08e1c343faf002e10"),
            new Source(@"Assets\ProjectSpark\GlobalServices\Runtime\SparkServiceCatalog.cs","c00877fabe0200c0a1e1f144d3aface9e4d24fcbfb68af25dafdfdebf4e06ad9"),
            new Source(@"Assets\ProjectSpark\GlobalServices\SheetsV1011\Editor\SheetsV1011Core.cs","cb94a83921322a494e485a5d30e4ebb6205ea8b64f8503d91453143dafe8ae34"),
            new Source(@"Assets\ProjectSpark\GlobalServices\SheetsV1011\Editor\SparkSheetsV1011Window.cs","76b88a4f4c164967b8b7b47a38c038714f047dd6079441ad97bda2b74d19f0d4"),
            new Source(@"Assets\ProjectSpark\NexusMonitor\Runtime\NexusLiveMonitor.cs","23db4890baa66dae333ba7ab612e7cf0e761da655e67b78fca7ef3bd6babd852"),
            new Source(@"Assets\ProjectSpark\NexusMonitorFit\SparkNexusFit.cs","c3ec4c6a4d40142755d81c1f7418b2d79c71b8c42c7e458e903d328a0726bf6f"),
            new Source(@"Assets\ProjectSpark\PCBVirtualStudio\Assets\ProjectSpark\PCBVirtualStudio\Runtime\SparkPCBStudioFactory.cs","e3454bf28ed21ae7ef6e1b972041cb143a66a4643e2613acbbf6fb6b6d2a5fcf"),
            new Source(@"Assets\ProjectSpark\SparkV5\Pro\Integration\Nexus\SparkNexusPanel.cs","7f440d87acb8f84f07988be3d07a9aa05bd53a0e48e4c3c2f49431bbff84fac2"),
            new Source(@"Assets\ProjectSpark\SparkV5\Pro\Integration\Nexus\SparkNexusWorkflow.cs","75aa2cf8301ef35d5e1461659b43c7206555ead5ec2774321d82812798b79e10"),
            new Source(@"Assets\ProjectSpark\SparkV5\Pro\Integration\SparkEngineeringControlPanel.cs","8ff8864ae057e6e1ed9fad9074f94b8df2551239fa034ec1ed46ddf4b8414782","5f47afc8c3e8740a4a0bf6c101f42b15ecca6b55ccd7b87afc8638880e09c306"),
            new Source(@"Assets\ProjectSpark\SparkV5\Pro\Integration\SparkEngineeringDevicePanel.cs","68e471cbc843eb74836d440e5d938da9c2d76fedfe4fd5366620142ace6b4a93"),
            new Source(@"Assets\ProjectSpark\SparkV5\Pro\Integration\SparkEngineeringMissionAdvisorPanel.cs","1c8687e4651e6f7a6a1d2be4055d1128be263d3e63236de5a0a98623662f1972","2516e8e3eeb350d7f6e3f7b3b82739f5852740e3533a5e3857144059d0345472"),
            new Source(@"Assets\ProjectSpark\SparkV5\Pro\Integration\SparkLabBeaconVisual.cs","f6875778423bbeabbdf124105af7b2601cfa799e20b5dd9bbe38625ef474a194"),
            new Source(@"Assets\ProjectSpark\SparkV5\Pro\Integration\SparkSuperAbilityDirector.cs","30a15610b6a269046a29eb82817a49255bb02efa6ab64a8a27bfaf76c802809c","780ba27e50373e7de086f2471fefcac7ce5eb5ead8fb073057edfa496b98fbe7"),
            new Source(@"Assets\ProjectSpark\SparkV5\Pro\Runtime\SparkProCharacter.cs","5a0dda284792f11663028c17a4fe5470a2aa82bbf41a53268983f435b3c4f733"),
            new Source(@"Assets\ProjectSpark\SparkV5\Runtime\SparkV5Face.cs","40783c1ec7c6234c851318caa0ffcaed396eb56812f6e465853be8d8d62aca08"),
            new Source(@"Assets\ProjectSpark\StabilityR2\Editor\SparkFontR2Window.cs","8f96f0d34b59b70de7a5bc442d3300926f88e3a94b3ce11b1debf2e072bac698"),
            new Source(@"Assets\My_Assets\_Project_Spark\Prefabs\Levels\Scripts\Runtime\SparkLevel65Factory.cs","5ed7ae34ae67284c1d22698626c419d4f7979d7fc5bc1f15d292b2c9b8a423af"),
            new Source(@"Assets\ProjectSpark\StabilityR60\Editor\SparkR60Profiler.cs","38bba1b675c9863f2aa974a996c91e9931fc5f327ae8b2bc378966a4f23800b0"),
            new Source(@"Assets\ProjectSpark\StabilityR61\Editor\SparkR61AutoChecker.cs","fbed8f0a860d5b7b77a379a8d1acbac5b3736e3299325348f5cfabe0e8dfcacb"),
            new Source(@"Assets\ProjectSpark\StabilityR62\Editor\SparkR62HotspotCollector.cs","186b22afec90bf7fd96eb274215419e68976ea59491c43ed09c6659de4ccc32b"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\AI\Tutorial System\Runtime\SparkTutorialResistorStateBridge.cs","0f3bfe8f13670db45a7783fcc39143e2aa025da57c63c44e3779a26033f639d8","4688f86cade16e6f787ff66006243c965796b2076187a4ae57ed6ec5d672f642"),
            new Source(@"Assets\ProjectSpark\FinalCharacter\Runtime\SparkFinalDesignB.cs","a7429a3a0b8ed1ca11e25b60f45e62aad81e476fe2924624a3819d4b82887d90"),
            new Source(@"Assets\ProjectSpark\FinalCharacter\Runtime\SparkFinalFace.cs","55a8a66aeda19ab7d74dfaea56f4a081daa375e068d0bb37bd20c3efe31d6dfd"),
            new Source(@"Assets\ProjectSpark\FinalCharacter\Runtime\SparkFinalRig.cs","fa9e04fed2025d7e814534a2c4e16d21cc62ecaf59e68b05681484e2b7301e95"),
            new Source(@"Assets\ProjectSpark\UnifiedEngineering\Runtime\SparkUnifiedEngineeringCoordinator.cs","351a1ff19b5480921d14e9d57d02308dbab2999fcbf5d939ce17cff0d9dfd0d3","67af0b4c72c99e50805791f0103e1d00a6acce88f363d05f19b8758639ed1499"),
            new Source(@"Assets\My_Assets\_Project_Spark\Prefabs\Levels\Level_120_Layout\RAX28\Unity\Gameplay\SparkLevel120Controls.cs","7d6ee7e34c8b1b7dc8aeeffa6cb1ccd25d69dc1a33892b726d610327539de6ee","cf5467b747df0317ceb4aeffddff649ff0e44f3f914f3ffe88de4e6a30cdc7c4"),
            new Source(@"Assets\ProjectSpark\UniversalVFX\Native\SparkVFXAutoDevices.cs","8b3002de26080f9642730f874f82ef93be868c956f8054dfc97eaa84d5e012e8","bbf0bb8b8ce0d95129f178675ea6062d41c5a93353e26c4c084b2e6171c048e1"),
            new Source(@"Assets\ProjectSpark\UniversalVFX\Native\SparkVFXAutonomous.cs","107aae1cce6cfe722efcc91ffa726a1f211682e6fb83af39df1e19076ba84581","ca75211aaf97445fa24cb1af52596b713e0c96df4c2c517c7641ca0085cea026"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Gameplay\BurnSystem\SparkResistorBurn.cs","b63f642ff023d35bd261fcd590d56512e51d5df57ffda64f3858a45cd15283e2"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Sell Buy System\SparkBurnedResistorRecyclePrompt.cs","95797da7d2c6748eae7dbf3d3c17360e8e2670499909d0144bc152dfe4f34147","a63d70babe4ba3bb038a0705d1db676a231adf0b039565171784c387e7012400"),
        };
        static readonly string[] Tests={"PRE-001 Protected source integrity before", "PRE-002 Editor environment and guardian gates", "TH-001 Native thermal initialization", "TH-002 Native electrical power input and invalid-input rejection", "TH-003 Heating and hot state", "TH-004 Failure event and zero power", "TH-005 Material slot replacement and char progression", "TH-006 Reset restores state and original material", "HS-001 Initial MainMenu hotspot", "PF-001 MainMenu idle", "PF-002 Level21 idle", "PF-003 Level21 native probes", "PF-004 Level120 idle", "PF-005 Level120 native probes", "HS-002 Level120 hotspot", "HS-003 Level21 hotspot", "RC-001 Inactive recycle prompt invariant", "REG-001 R6.1.4 performance comparison", "VIS-001 Game View screenshot evidence", "POST-001 Protected source integrity after", "POST-002 Cleanup and guardian gates", "FULL-001 Native recycle transaction", "FULL-002 Circuit construction and electrical measurements", "FULL-003 AI actions and character motion", "FULL-004 Full electrical lifecycle regression", "FULL-005 All levels and progression", "FULL-006 V10.12 isolated tests and evidence re-audit (Edit Mode)", "FULL-007 Android device and production certification"};
        sealed class Check { public string state="NOT_RUN", detail=""; }
        static Check[] checks;
        static string folder="", status="Idle", desktopZip="";
        static bool running, ending, oldBackground, backgroundSaved, captureImages, hookInstalled, ownPerf, ownHot, preflightOnlyRun, diagnosticsOnlyRun;
        static int phase, errors, warnings, frame, thermalEvents, initialIndex, quality, screenWidth, screenHeight;
        static double deadline, nextPoll, lastHeartbeat, warmStart, startTime, thermalStart;
        static long beats, warmBeats;
        static string initialId, initialScene, currentHotLabel, expectedHotId, perfFolder, hotFolder;
        static int expectedHotIndex, currentHotCheck;
        static Type perfType, hotType, r60Type, standaloneHotType;
        static LevelGamePlayManager manager;
        static SparkNativeCampaignMap approved;
        static GameObject fixture;
        static SparkResistorBurn burn;
        static MeshRenderer meshRenderer;
        static Material original, burned;
        static Mesh mesh;
        static float ambient;
        static readonly List<string> images=new List<string>();
        static readonly Dictionary<(string Message,string Origin),int> warningDetails=new();
        static int selectedHotspotLevel;
        static readonly string[] PerfLabels={"MainMenu_Idle","Level21_Idle","Level21_NativeSelectionProbe","Level120_Idle","Level120_NativeSelectionProbe"};
        // Exact R6.1.4 evidence from 2026-12-11. Raw values and source settings are bundled separately.
        static readonly string[] HotFiles={"Session.txt","Completion.txt","Hierarchy.csv","Frames.csv","TopCPU.csv","TopGC.csv"};
        static readonly string[] PerfFiles={"Session.txt","Completion.txt","Environment.csv","Heartbeat.csv","ProbeDiscovery.csv","Statistics.csv","Workloads.csv"};
        [StructLayout(LayoutKind.Sequential)] struct MemoryStatus { public uint length,load; public ulong totalPhys,availPhys,totalPageFile,availPageFile,totalVirtual,availVirtual,availExtendedVirtual; }
        [DllImport("kernel32.dll",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)] static extern bool GlobalMemoryStatusEx(ref MemoryStatus value);
        bool screenshotOptIn;
        Vector2 scroll;
        static string Root=>Path.GetFullPath(Path.Combine(Application.dataPath,".."));
        static string N(double v)=>v.ToString("F4",Inv);
        static string Q(string s)=>"\""+(s??"").Replace("\"","\"\"").Replace("\r"," ").Replace("\n"," ")+"\"";
        static string Hash(string path){using(var s=File.OpenRead(path))using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(s)).Replace("-","").ToLowerInvariant();}
        static ulong Free(){if(Application.platform!=RuntimePlatform.WindowsEditor)throw new InvalidOperationException("Windows Editor required");var m=new MemoryStatus{length=(uint)Marshal.SizeOf(typeof(MemoryStatus))};if(!GlobalMemoryStatusEx(ref m))throw new InvalidOperationException("Memory query failed");return m.availPhys;}
        [MenuItem("Project Spark/Stability/SENTINEL R6.5")]
        static void Open(){GetWindow<SparkSentinelR65>("SPARK SENTINEL").minSize=new Vector2(520,460);}
        void OnGUI(){
            scroll=EditorGUILayout.BeginScrollView(scroll);
            GUILayout.Label("SPARK // SENTINEL R6.5.3 - OWNED PROFILER CAPTURE",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Run automatic verification in a verified Sentinel test profile. This project can run read-only preflight. The test-profile supervisor verifies PlayerPrefs, file saves, and production service gates before opening Play Mode.",MessageType.Info);
            using(new EditorGUI.DisabledScope(running)){
                screenshotOptIn=EditorGUILayout.ToggleLeft("Include Game View screenshots in the report (optional)",screenshotOptIn);
                if(!EditorApplication.isPlayingOrWillChangePlaymode&&GUILayout.Button("RUN IN ISOLATED PROJECT",GUILayout.Height(32)))
                    status=SparkSentinelProfile.LaunchFromDashboard();
                if(GUILayout.Button("CHECK PREFLIGHT ONLY (read-only)",GUILayout.Height(26))) Begin(false,true);
                using(new EditorGUI.DisabledScope(!SparkSentinelProfile.Verified||!EditorApplication.isPlaying||EditorApplication.isPaused||EditorApplication.isCompiling))
                    if(GUILayout.Button("RUN AUTOMATIC LOCAL VERIFICATION",GUILayout.Height(38))) Begin(screenshotOptIn);
            }
            EditorGUILayout.HelpBox(status,MessageType.None);
            if(running && GUILayout.Button("STOP AND SAVE")) Finish("USER_STOP");
            if(checks!=null)for(int i=0;i<checks.Length;i++){
                EditorGUILayout.LabelField(Tests[i],checks[i].state,EditorStyles.miniLabel);
                if(!string.IsNullOrEmpty(checks[i].detail)) EditorGUILayout.LabelField(checks[i].detail,EditorStyles.wordWrappedMiniLabel);
            }
            if(!running&&!string.IsNullOrEmpty(folder)&&Directory.Exists(folder)&&GUILayout.Button("Open report folder")) EditorUtility.RevealInFinder(folder);
            if(!running&&File.Exists(desktopZip)&&GUILayout.Button("Show consolidated ZIP")) EditorUtility.RevealInFinder(desktopZip);
            EditorGUILayout.EndScrollView();
        }
        void OnInspectorUpdate(){if(running&&phase!=5&&phase!=7)Repaint();}
        static Type ResolveType(string name){Type found=null;foreach(var a in AppDomain.CurrentDomain.GetAssemblies()){var t=a.GetType(name,false);if(t==null)continue;if(found!=null)throw new InvalidOperationException("Ambiguous tool "+name);found=t;}return found??throw new InvalidOperationException("Missing tool "+name);}
        static FieldInfo Field(Type t,string n)=>t.GetField(n,StaticFlags)??throw new MissingFieldException(t.FullName,n);
        static bool Busy(Type t,string n)=>(bool)Field(t,n).GetValue(null);
        static string ChildFolder(Type t)=>(string)Field(t,"folder").GetValue(null);
        static object Call(Type t,string n,Type[] sig,params object[] args){var m=t.GetMethod(n,StaticFlags,null,sig,null)??throw new MissingMethodException(t.FullName,n);return m.Invoke(null,args);}
        static void Mark(int i,string s,string d){checks[i].state=s;checks[i].detail=d;WriteChecks();}
        static void WriteChecks(){if(string.IsNullOrEmpty(folder)||checks==null)return;using(var w=new StreamWriter(Path.Combine(folder,"Verification.csv"))){w.WriteLine("Check,Status,Detail");for(int i=0;i<checks.Length;i++)w.WriteLine(Q(Tests[i])+","+Q(checks[i].state)+","+Q(checks[i].detail));}}
        static bool Audit(string name){int count=0;using(var w=new StreamWriter(Path.Combine(folder,name))){w.WriteLine("Path,ExpectedSHA256,ActualSHA256,Match,OriginalBaselineSHA256");foreach(var s in Sources){string actual="MISSING";try{actual=Hash(Path.Combine(Root,s.path));}catch{ }bool match=actual==s.hash;if(match)count++;w.WriteLine(Q(s.path)+","+s.hash+","+actual+","+match+","+s.baseline);}}return count==Sources.Length;}
        static bool Identity(int index,string id){return manager&&manager.isActiveAndEnabled&&manager.ActiveLevelIndex==index&&manager.ActiveLevel&&manager.ActiveLevel.LevelId==id&&SceneManager.GetActiveScene().path==initialScene;}
        static NativeLevelBinding Binding(int n){foreach(var b in approved.entries)if(b.catalogLevel==n)return b;throw new InvalidOperationException("Missing approved level "+n);}
        static void ResolveNative(){
            var arr=Object.FindObjectsByType<LevelGamePlayManager>(FindObjectsSortMode.None);
            manager=null;foreach(var m in arr){if(!m.isActiveAndEnabled)continue;if(manager)throw new InvalidOperationException("Multiple active managers");manager=m;}
            if(!manager||!manager.ActiveLevel)throw new InvalidOperationException("Active native level required");
            approved=(SparkNativeCampaignMap)Call(perfType,"ResolveMap",new[]{typeof(LevelGamePlayManager)},manager);
            if(!approved)throw new InvalidOperationException("No approved campaign map");
            initialIndex=manager.ActiveLevelIndex;initialId=manager.ActiveLevel.LevelId;
            foreach(int n in new[]{21,120}){var b=Binding(n);var def=manager.GetLevel(b.nativeIndex);if(!def||def.LevelId!=b.stableId||!manager.IsCampaignLevel(b.nativeIndex)||!manager.CanStartLevel(b.nativeIndex))throw new InvalidOperationException("Approved Level "+n+" locked or unavailable");}
        }
        sealed class SentinelHeartbeatMarker{}
        static bool AddHook(ref PlayerLoopSystem node){if(node.type==typeof(UnityEngine.PlayerLoop.Update)){var list=new List<PlayerLoopSystem>(node.subSystemList??Array.Empty<PlayerLoopSystem>());list.Add(new PlayerLoopSystem{type=typeof(SentinelHeartbeatMarker),updateDelegate=Heartbeat});node.subSystemList=list.ToArray();return true;}var children=node.subSystemList;if(children==null)return false;for(int i=0;i<children.Length;i++)if(AddHook(ref children[i]))return true;return false;}
        static bool Strip(ref PlayerLoopSystem node){var children=node.subSystemList;if(children==null)return false;bool changed=false;var list=new List<PlayerLoopSystem>(children.Length);foreach(var entry in children){var c=entry;if(c.type==typeof(SentinelHeartbeatMarker)){changed=true;continue;}if(Strip(ref c))changed=true;list.Add(c);}if(changed)node.subSystemList=list.ToArray();return changed;}
        static void InstallHook(){var loop=PlayerLoop.GetCurrentPlayerLoop();Strip(ref loop);if(!AddHook(ref loop))throw new InvalidOperationException("Update PlayerLoop unavailable");hookInstalled=true;PlayerLoop.SetPlayerLoop(loop);frame=Time.frameCount;lastHeartbeat=EditorApplication.timeSinceStartup;}
        static void RemoveHook(){if(!hookInstalled)return;var loop=PlayerLoop.GetCurrentPlayerLoop();if(Strip(ref loop))PlayerLoop.SetPlayerLoop(loop);hookInstalled=false;}
        static void Heartbeat(){if(!running||ending)return;int n=Time.frameCount;if(n!=frame){frame=n;beats++;lastHeartbeat=EditorApplication.timeSinceStartup;}}
        static void FocusGame(){EditorWindow found=null;foreach(var w in Resources.FindObjectsOfTypeAll<EditorWindow>()){if(!w||w.GetType().FullName!="UnityEditor.GameView")continue;if(found)return;found=w;}if(found)found.Focus();}
        // Diagnose each independent prerequisite; never change project settings to satisfy a gate.
        static void Gate<T>(List<string> rows,List<string> blocked,string name,string required,Func<T> read,Func<T,bool> acceptable){
            string actual="",result="BLOCKED";
            try{
                T value=read();actual=Convert.ToString(value,Inv)??"";
                if(acceptable(value))result="PASS";
            }catch(Exception ex){actual="Unavailable: "+ex.GetBaseException().GetType().Name+": "+ex.GetBaseException().Message;}
            if(result!="PASS")blocked.Add(name+" (actual: "+actual+")");
            rows.Add(Q(name)+","+Q(required)+","+Q(actual)+","+Q(result));
        }
        static void RequirePreflight(){
            var rows=new List<string>{"Gate,Required,Actual,Status"};var blocked=new List<string>();
            Gate(rows,blocked,"Play Mode","True",()=>EditorApplication.isPlaying,v=>v);
            Gate(rows,blocked,"Editor paused","False",()=>EditorApplication.isPaused,v=>!v);
            Gate(rows,blocked,"Compiling","False",()=>EditorApplication.isCompiling,v=>!v);
            Gate(rows,blocked,"Compilation failure","False",()=>EditorUtility.scriptCompilationFailed,v=>!v);
            Gate(rows,blocked,"Unity version","6000.3.19f1",()=>Application.unityVersion,v=>v=="6000.3.19f1");
            Gate(rows,blocked,"Active build target","Android",()=>EditorUserBuildSettings.activeBuildTarget,v=>v==BuildTarget.Android);
            Gate(rows,blocked,"Android package identifier","com.sarabix.spark",()=>PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android),v=>v=="com.sarabix.spark");
            Gate(rows,blocked,"Graphics API","Direct3D11",()=>SystemInfo.graphicsDeviceType,v=>v==GraphicsDeviceType.Direct3D11);
            Gate(rows,blocked,"Active scene name","MainMenu",()=>SceneManager.GetActiveScene().name,v=>v=="MainMenu");
            Gate(rows,blocked,"Available physical RAM (GiB)",">=5",()=>Free()/(double)GiB,v=>v>=5.0);
            Gate(rows,blocked,"Guardian gates closed","True",()=>RemoteV1091Signed.GatesClosed,v=>v);
            Gate(rows,blocked,"R6.1.4 checker idle","True",()=>{perfType=ResolveType("ProjectSpark.Stability.R61.Editor.SparkR61AutoChecker");return !Busy(perfType,"running");},v=>v);
            Gate(rows,blocked,"R6.2 hotspot tool idle","True",()=>{standaloneHotType=ResolveType("ProjectSpark.Stability.R62.Editor.SparkR62HotspotCollector");hotType=typeof(SparkSentinelOwnedHotspot);return !Busy(standaloneHotType,"active")&&!Busy(hotType,"active");},v=>v);
            Gate(rows,blocked,"R6.0 profiler idle","True",()=>{r60Type=ResolveType("ProjectSpark.Stability.R60.Editor.SparkR60Profiler");return !Busy(r60Type,"running");},v=>v);
            Gate(rows,blocked,"Profiler recording","False",()=>ProfilerDriver.enabled,v=>!v);
            Gate(rows,blocked,"Profiler targets Editor","False",()=>ProfilerDriver.profileEditor,v=>!v);
            Gate(rows,blocked,"Deep Profiling","False",()=>ProfilerDriver.deepProfiling,v=>!v);
            rows.Add(Q("CPU profiler area during idle")+","+Q("Verified during owned capture")+","+Q(ProfilerDriver.IsAreaEnabled(UnityEngine.Profiling.ProfilerArea.CPU).ToString())+","+Q("DEFERRED"));
            // This query is read-only. A valid resolution is required, but baseline comparability is evaluated later.
            Gate(rows,blocked,"Main Game View size","Positive dimensions",()=>{var size=Handles.GetMainGameViewSize();screenWidth=Mathf.RoundToInt(size.x);screenHeight=Mathf.RoundToInt(size.y);return screenWidth+"x"+screenHeight;},v=>screenWidth>0&&screenHeight>0);
            if(blocked.Count==0){
                Gate(rows,blocked,"Native campaign and access","Approved map, native identity, Levels 21 and 120 accessible",()=>{initialScene=SceneManager.GetActiveScene().path;ResolveNative();return "Approved map; initial level "+initialId;},v=>true);
            }else rows.Add(Q("Native campaign and access")+","+Q("Approved map, native identity, Levels 21 and 120 accessible")+","+Q("Skipped until other gates pass")+","+Q("NOT_RUN"));
            File.WriteAllLines(Path.Combine(folder,"Preflight.csv"),rows);
            if(blocked.Count>0)throw new InvalidOperationException("Preflight blocked: "+string.Join("; ",blocked)+". See Preflight.csv.");
        }
        static string RunMode => preflightOnlyRun ? "PREFLIGHT_ONLY" : selectedHotspotLevel != 0
            ? "ISOLATED_LEVEL_" + selectedHotspotLevel + "_HOTSPOT" : diagnosticsOnlyRun ? "THERMAL_AND_HOTSPOTS" : "AUTOMATIC_SUITE";
        static void Begin(bool screenshots,bool preflightOnly=false,bool diagnosticsOnly=false,int hotspotLevel=0){
            if(running||ending)return;
            if(!preflightOnly&&!SparkSentinelProfile.Verified){status="BLOCKED: verified temporary profile required.";return;}
            diagnosticsOnlyRun = diagnosticsOnly;
            selectedHotspotLevel = hotspotLevel;
            warningDetails.Clear();
            checks=new Check[Tests.Length];for(int i=0;i<checks.Length;i++)checks[i]=new Check();
            folder="";desktopZip="";phase=-1;images.Clear();errors=warnings=0;ownPerf=ownHot=hookInstalled=backgroundSaved=false;manager=null;approved=null;fixture=null;burn=null;meshRenderer=null;original=burned=null;mesh=null;captureImages=screenshots&&!preflightOnly;preflightOnlyRun=preflightOnly;perfType=hotType=r60Type=standaloneHotType=null;
            perfFolder=hotFolder="";startTime=EditorApplication.timeSinceStartup;
            try{
                folder=Path.Combine(Root,"Reports","SparkSentinelR653",DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff",Inv)+"_"+Guid.NewGuid().ToString("N").Substring(0,8));Directory.CreateDirectory(folder);
                for(int i=21;i<checks.Length;i++)Mark(i,"NOT_RUN","No reviewed isolated driver / release scope; not certified");
                if(!Audit("IntegrityBefore.csv")){Mark(0,"FAIL","Unexpected or missing protected file. Install R6.3.1 and resolve drift before testing.");throw new InvalidOperationException("Protected source integrity failed");}Mark(0,"PASS",Sources.Length+" expected file hashes matched");
                RequirePreflight();quality=QualitySettings.GetQualityLevel();
                File.WriteAllLines(Path.Combine(folder,"Session.txt"),new[]{"Schema=Spark.Sentinel.R65.v1.3","RunMode="+RunMode,"StartUtc="+DateTime.UtcNow.ToString("o"),"Unity="+Application.unityVersion,"GraphicsAPI="+SystemInfo.graphicsDeviceType,"Screen="+screenWidth+"x"+screenHeight,"Quality="+quality,"Scene="+initialScene,"Campaign="+approved.campaignId,"ApprovedMap="+approved.approvedFingerprint,"InitialNativeIndex="+initialIndex,"InitialLevelId="+initialId,"SaveIsolation="+(SparkSentinelProfile.Verified?"NAMESPACE_CANARY_PASS_FINAL_DIGEST_PENDING":"PREFLIGHT_ONLY"),"ProfilerTarget=LOCAL_PLAY_MODE","BenchmarkOrder="+(diagnosticsOnlyRun?"SEPARATE_DIAGNOSTIC_SESSION":"CLEAN_BEFORE_FIXTURES_AND_HOTSPOTS"),"BuildPerformed=false","FullGameplayCertification=false","Production=BLOCKED_AT_PREFLIGHT","ScreenshotsOptIn="+captureImages});
                Mark(1,"PASS","Local preflight and native access checks; not full compilation or save isolation certification");
                if(preflightOnlyRun){Finish("PREFLIGHT_ONLY");return;}
                running=true;ending=false;beats=0;nextPoll=0;oldBackground=Application.runInBackground;backgroundSaved=true;Application.runInBackground=true;
                EditorApplication.update+=Tick;EditorApplication.playModeStateChanged+=PlayChanged;AssemblyReloadEvents.beforeAssemblyReload+=Reload;EditorApplication.quitting+=Quit;Application.logMessageReceived+=Log;
                InstallHook();FocusGame();phase=0;deadline=EditorApplication.timeSinceStartup+45;status="Waiting for real gameplay frames";
            }catch(Exception e){if(checks[1].state=="NOT_RUN"||checks[1].state=="PASS")Mark(1,"BLOCKED",e.GetType().Name+": "+e.Message);Finish("PREFLIGHT_OR_START_FAILED");}
        }
        static void SetPrivate(string name,object value){var field=typeof(SparkResistorBurn).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic);if(field==null)throw new MissingFieldException(name);field.SetValue(burn,value);}
        static void StartThermal(){
            // New disposable renderer and native Burn behaviour; no circuit, shelf, scene asset or real resistor is changed.
            fixture=new GameObject("__SparkSentinelThermalFixture");fixture.SetActive(false);fixture.hideFlags=HideFlags.HideAndDontSave;fixture.transform.position=new Vector3(0,-10000,0);
            var shader=Shader.Find("Universal Render Pipeline/Unlit");if(!shader)shader=Shader.Find("Unlit/Color");if(!shader)throw new InvalidOperationException("Fixture shader unavailable");
            original=new Material(shader){hideFlags=HideFlags.HideAndDontSave};burned=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
            mesh=new Mesh{hideFlags=HideFlags.HideAndDontSave};mesh.vertices=new[]{Vector3.zero,Vector3.right,Vector3.up};mesh.triangles=new[]{0,1,2};mesh.RecalculateBounds();fixture.AddComponent<MeshFilter>().sharedMesh=mesh;
            meshRenderer=fixture.AddComponent<MeshRenderer>();meshRenderer.sharedMaterial=original;
            burn=fixture.AddComponent<SparkResistorBurn>();SetPrivate("heatedRenderers",new Renderer[]{meshRenderer});SetPrivate("burnedMaterial",burned);SetPrivate("swapMaterialOnFailure",true);
            thermalEvents=0;burn.Failed+=ThermalFailed;fixture.SetActive(true);ambient=burn.TemperatureC;
            bool init=burn.State==SparkResistorBurn.BurnState.Normal&&!burn.IsFailed&&Mathf.Abs(ambient-25f)<.001f&&burn.PowerWatts==0f&&meshRenderer.sharedMaterial==original;
            Mark(2,init?"PASS":"FAIL","Native Awake/OnEnable; default ambient="+N(ambient));
            burn.SetElectricalState(-3f,2f);bool power=Mathf.Abs(burn.PowerWatts-6f)<.001f;burn.SetElectricalState(float.NaN,2f);power&=burn.PowerWatts==0f;burn.SetDissipatedPower(float.PositiveInfinity);power&=burn.PowerWatts==0f;burn.SetDeenergized();power&=burn.PowerWatts==0f;
            Mark(3,power?"PASS":"FAIL","6 W absolute input; NaN/Infinity rejected; deenergized zero");
            burn.SetDissipatedPower(5f);thermalStart=EditorApplication.timeSinceStartup;deadline=thermalStart+30;phase=1;status="Native thermal fixture heating";
        }
        static void ThermalFailed(SparkResistorBurn b){if(b==burn)thermalEvents++;}
        static void CleanFixture(){if(burn)burn.Failed-=ThermalFailed;if(fixture){fixture.SetActive(false);Object.DestroyImmediate(fixture);}if(mesh)Object.DestroyImmediate(mesh);if(original)Object.DestroyImmediate(original);if(burned)Object.DestroyImmediate(burned);fixture=null;burn=null;meshRenderer=null;mesh=null;original=burned=null;}
        static void EndThermal(){
            bool failure=burn.IsFailed&&burn.State==SparkResistorBurn.BurnState.Failed&&burn.PowerWatts==0f&&thermalEvents==1;burn.SetDissipatedPower(25f);failure&=burn.PowerWatts==0f;
            Mark(5,failure?"PASS":"FAIL","Native failed state; failure event count="+thermalEvents+"; zero power latch");
            bool mat=meshRenderer.sharedMaterial==burned&&burn.MeshBurnProgress>0.1f;Mark(6,mat?"PASS":"FAIL","Runtime fixture material slot and native progressive char="+N(burn.MeshBurnProgress)+"; not authored VFX quality");
            burn.ResetBurn();bool reset=!burn.IsFailed&&burn.State==SparkResistorBurn.BurnState.Normal&&Mathf.Abs(burn.TemperatureC-ambient)<.001f&&burn.PowerWatts==0f&&burn.MeshBurnProgress==0f&&meshRenderer.sharedMaterial==original;
            Mark(7,reset?"PASS":"FAIL","Native ResetBurn restored state, ambient, power, char and original material");CleanFixture();
            CheckRecycleIdle();StartWarm("MainMenu_Idle",8,initialIndex,initialId);
        }
        static void CheckRecycleIdle(){
            // Read-only observation of the actual prompt cache; never call recycle or alter shelf state.
            var items=Object.FindObjectsByType<SparkBurnedResistorRecyclePrompt>(FindObjectsSortMode.None);int inspected=0,stale=0;bool unavailable=false;
            foreach(var item in items){if(!item.isActiveAndEnabled)continue;var t=item.GetType();var bin=t.GetField("recycleBin",BindingFlags.Instance|BindingFlags.NonPublic)?.GetValue(item);if(!(bin is Object obj)||!obj){unavailable=true;continue;}var active=bin.GetType().GetProperty("IsRecycleBinActive",BindingFlags.Instance|BindingFlags.Public);if(active==null){unavailable=true;continue;}if((bool)active.GetValue(bin,null))continue;var cache=t.GetField("prompts",BindingFlags.Instance|BindingFlags.NonPublic)?.GetValue(item) as System.Collections.IDictionary;if(cache==null){unavailable=true;continue;}inspected++;stale+=cache.Count;}
            Mark(16,inspected==0||unavailable?"BLOCKED":stale==0?"PASS":"OPEN","Read-only inactive-bin cache observation: "+inspected+" prompts inspected; "+stale+" cached entries; not a recycle transaction");
        }
        static void StartWarm(string label,int check,int index,string id){currentHotLabel=label;currentHotCheck=check;expectedHotIndex=index;expectedHotId=id;phase=3;warmStart=EditorApplication.timeSinceStartup;warmBeats=beats;deadline=warmStart+120;status="Settling: "+label;FocusGame();}
        static void ImageRequest(){if(!captureImages)return;string name="GameView_"+currentHotLabel+".png";images.Add(name);ScreenCapture.CaptureScreenshot(Path.Combine(folder,name));}
        static bool ImageValid(string name){try{using(var s=File.OpenRead(Path.Combine(folder,name))){var sig=new byte[8];if(s.Read(sig,0,8)!=8||s.Length<64)return false;return sig[0]==137&&sig[1]==80&&sig[2]==78&&sig[3]==71&&sig[4]==13&&sig[5]==10&&sig[6]==26&&sig[7]==10;}}catch{return false;}}
        static string ValidateChild(string child,string baseName,string previous){if(string.IsNullOrEmpty(child)||child==previous)throw new InvalidOperationException("Child did not create a fresh report");var p=Path.GetFullPath(child);var parent=Path.Combine(Root,"Reports",baseName)+Path.DirectorySeparatorChar;if(!p.StartsWith(parent,StringComparison.OrdinalIgnoreCase)||!Directory.Exists(p)||!string.Equals(Path.GetDirectoryName(p).TrimEnd(Path.DirectorySeparatorChar),parent.TrimEnd(Path.DirectorySeparatorChar),StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Unexpected child report directory");return p;}
        static void CopyFiles(string source,string dest,string[] names){Directory.CreateDirectory(dest);foreach(var n in names){var path=Path.Combine(source,n);if(File.Exists(path))File.Copy(path,Path.Combine(dest,n),false);}}
        static Dictionary<string,string> ReadKV(string p){var d=new Dictionary<string,string>(StringComparer.Ordinal);foreach(var line in File.ReadAllLines(p)){int eq=line.IndexOf('=');if(eq>0)d[line.Substring(0,eq)]=line.Substring(eq+1);}return d;}
        static string Get(Dictionary<string,string> d,string key)=>d.TryGetValue(key,out string v)?v:"";
        static void StartHot(){
            if(!Identity(expectedHotIndex,expectedHotId))throw new InvalidOperationException("Native identity changed before hotspot");
            ulong available=Free();
            if(available<5*GiB){Mark(currentHotCheck,"BLOCKED","R6.2 requires >=5 GiB free RAM; observed "+N(available/(double)GiB)+" GiB");AdvanceHot();return;}
            if(Busy(hotType,"active")||Busy(standaloneHotType,"active")||Busy(perfType,"running")||ProfilerDriver.enabled)throw new InvalidOperationException("Competing profiler");
            RemoveHook();string previous=ChildFolder(hotType);ownHot=true;
            Call(hotType,"Begin",new[]{typeof(string)},currentHotLabel);
            if(!Busy(hotType,"active")){ownHot=false;string failedFolder=ChildFolder(hotType);if(!string.IsNullOrEmpty(failedFolder)&&failedFolder!=previous&&File.Exists(Path.Combine(failedFolder,"Completion.txt"))){hotFolder=ValidateChild(failedFolder,"SparkSentinelOwnedHotspots",previous);FinishHot();return;}Mark(currentHotCheck,"BLOCKED","Owned hotspot did not start: "+(string)Field(hotType,"status").GetValue(null));if(ProfilerDriver.enabled){Finish("HOTSPOT_RECORDING_NOT_RESTORED");return;}InstallHook();AdvanceHot();return;}
            hotFolder=ValidateChild(ChildFolder(hotType),"SparkSentinelOwnedHotspots",previous);phase=5;deadline=EditorApplication.timeSinceStartup+90;status="Capturing hotspot: "+currentHotLabel;
        }
        static void FinishHot(){
            ownHot=false;string dest=Path.Combine(folder,"Hotspots",currentHotLabel);CopyFiles(hotFolder,dest,HotFiles);
            var c=ReadKV(Path.Combine(dest,"Completion.txt"));var s=ReadKV(Path.Combine(dest,"Session.txt"));
            bool ok=Get(c,"Reason")=="CAPTURE_FINISHED"&&Get(c,"CleanupOK")=="True"&&Get(c,"RuntimeErrors")=="0"&&Get(c,"TruncatedFrames")=="0"&&int.TryParse(Get(c,"ProfiledFrames"),out int count)&&count>=3&&Get(s,"Schema")=="Spark.Sentinel.OwnedHotspots.v1"&&Get(c,"CPUObservedDuringCapture")=="True"&&Get(c,"RecordingRestoredOff")=="True"&&Get(s,"WorkloadLabel")==currentHotLabel&&Identity(expectedHotIndex,expectedHotId);
            Mark(currentHotCheck,ok?"PASS":"FAIL","Native identity before/after; owned hotspot: "+Get(c,"Reason")+"; frames="+Get(c,"ProfiledFrames")+"; CPU observed="+Get(c,"CPUObservedDuringCapture"));if(Get(c,"CleanupOK")!="True"||ProfilerDriver.enabled){Finish("HOTSPOT_CLEANUP_FAILED");return;}InstallHook();AdvanceHot();
        }
        static void AdvanceHot(){
            if(selectedHotspotLevel!=0){Finish("SUPPORTED_RUN_FINISHED");return;}
            if(currentHotCheck==8||currentHotCheck==14){
                bool level120=currentHotCheck==8;
                var b=Binding(level120?120:21);
                int check=level120?14:15;
                if(!manager.CanStartLevel(b.nativeIndex)||!manager.StartLevel(b.nativeIndex)){
                    Mark(check,"BLOCKED","Native level start rejected");
                    Finish("SUPPORTED_RUN_FINISHED_WITH_OPEN_TESTS");return;
                }
                StartWarm(level120?"Level120_Idle":"Level21_Idle",check,b.nativeIndex,b.stableId);return;
            }
            Finish("SUPPORTED_RUN_FINISHED");
        }
        static void StartPerf(){
            if(!Identity(initialIndex,initialId))throw new InvalidOperationException("Initial native identity changed");if(Busy(perfType,"running")||Busy(hotType,"active")||Busy(standaloneHotType,"active")||ProfilerDriver.enabled)throw new InvalidOperationException("Competing profiler");
            RemoveHook();string previous=ChildFolder(perfType);ownPerf=true;Call(perfType,"Begin",new[]{typeof(bool)},true);
            if(!Busy(perfType,"running")){ownPerf=false;throw new InvalidOperationException("R6.1.4 did not start");}
            perfFolder=ValidateChild(ChildFolder(perfType),"SparkStabilityR614",previous);phase=7;deadline=EditorApplication.timeSinceStartup+900;status="Running R6.1.4 automatic five-workload suite";
        }
        static List<string[]> Csv(string p){var result=new List<string[]>();foreach(var line in File.ReadAllLines(p)){var row=new List<string>();var b=new System.Text.StringBuilder();bool quoted=false;for(int i=0;i<line.Length;i++){char ch=line[i];if(ch=='\"'){if(quoted&&i+1<line.Length&&line[i+1]=='\"'){b.Append('\"');i++;}else quoted=!quoted;}else if(ch==','&&!quoted){row.Add(b.ToString());b.Clear();}else b.Append(ch);}if(quoted)throw new FormatException("Incomplete CSV quote");row.Add(b.ToString());result.Add(row.ToArray());}return result;}
        static void FinishPerf(){
            ownPerf=false;string dest=Path.Combine(folder,"Performance");CopyFiles(perfFolder,dest,PerfFiles);
            for(int i=0;i<PerfLabels.Length;i++){string sub=(i+1).ToString("00",Inv)+"_"+PerfLabels[i];CopyFiles(Path.Combine(perfFolder,sub),Path.Combine(dest,sub),new[]{"Samples.csv","CounterAvailability.csv"});}
            var comp=ReadKV(Path.Combine(dest,"Completion.txt"));var session=ReadKV(Path.Combine(dest,"Session.txt"));var rows=Csv(Path.Combine(dest,"Workloads.csv"));
            bool clean=Get(comp,"CleanupOK")=="True"&&Get(comp,"FrameHookRemoved")=="True"&&Get(comp,"RuntimeErrorMentions")=="0"&&Get(comp,"FrustumMentions")=="0"&&Get(comp,"QuaternionAssertionMentions")=="0"&&Get(session,"Schema")=="Spark.R61.AutoChecker.v1.4";
            for(int i=0;i<5;i++){string[] r=null;for(int j=1;j<rows.Count;j++)if(rows[j].Length>=17&&rows[j][0]==PerfLabels[i]){if(r!=null)throw new FormatException("Duplicate workload");r=rows[j];}
                int cat=i==0?0:i<3?21:120;int ix=cat==0?initialIndex:Binding(cat).nativeIndex;string id=cat==0?initialId:Binding(cat).stableId;
                bool ok=clean&&r!=null&&r[1]==ix.ToString(Inv)&&r[2]==id&&r[3]=="CAPTURE_COMPLETE"&&int.TryParse(r[5],out int samples)&&samples>=30;
                if(ok&&(i==2||i==4))ok=int.TryParse(r[7],out int calls)&&calls>0&&int.TryParse(r[8],out int hits)&&hits>0&&r[13]!="0";
                Mark(9+i,ok?"PASS":r!=null&&r[3]=="BLOCKED"?"BLOCKED":"FAIL",r==null?"Missing workload":r[3]+"; samples="+r[5]+"; probes="+r[8]+"/"+r[7]);
            }
            CompareBaseline(dest,session);if(!clean){Finish("CHILD_PERFORMANCE_CLEANUP_OR_RUNTIME_ERROR");return;}
            var b=Binding(120);if(!Identity(b.nativeIndex,b.stableId)){Mark(14,"BLOCKED","Level 120 not active after suite");Mark(15,"BLOCKED","Native workload sequence incomplete");Finish("SUPPORTED_RUN_FINISHED_WITH_OPEN_TESTS");return;}
            if(!manager.CanStartLevel(initialIndex)||!manager.StartLevel(initialIndex)){
                Finish("NATIVE_BASELINE_RESTORE_REJECTED");return;
            }
            InstallHook();phase=6;warmBeats=beats;deadline=EditorApplication.timeSinceStartup+45;
            status="Waiting for MainMenu workload before thermal tests";
        }
        static void CompareBaseline(string dest,Dictionary<string,string> session){
            bool comparable=Get(session,"Screen")=="1920x1080"&&Get(session,"Quality")=="0"&&Get(session,"GraphicsAPI")=="Direct3D11"&&Get(session,"Unity")=="6000.3.19f1"&&Get(session,"InitialNativeIndex")=="0"&&Get(session,"InitialLevelId")=="LEVEL_01"&&Get(session,"Campaign")=="ProjectSparkAcademy"&&Get(session,"ApprovedMap")=="efb152028db672555b2e379e46d054381b72e9dba9eea74b221b0ea984518eb5";
            if(!comparable){Mark(17,"BLOCKED","Baseline environment / initial identity mismatch; do not compare");return;}
            var data=Csv(Path.Combine(dest,"Statistics.csv"));int compared=0,review=0;
            using(var w=new StreamWriter(Path.Combine(folder,"Regression.csv"))){w.WriteLine("Workload,Metric,Statistic,Baseline,Current,PercentChange,Assessment");foreach(var b in Baseline){int i=Array.IndexOf(PerfLabels,b.workload);if(i<0||checks[9+i].state!="PASS")continue;foreach(var r in data){if(r.Length!=6||r[0]!=b.workload||r[1]!=b.metric||!int.TryParse(r[2],out int n)||n<30)continue;double[] values={b.p50,b.p95};for(int j=0;j<2;j++){if(values[j]<=0||!double.TryParse(r[3+j],NumberStyles.Float,Inv,out double current)||double.IsNaN(current)||double.IsInfinity(current))continue;double pct=(current/values[j]-1)*100;string assessment=pct>15?"REVIEW_INCREASE":pct< -15?"OBSERVED_DECREASE":"WITHIN_15_PERCENT";if(pct>15)review++;compared++;w.WriteLine(Q(b.workload)+","+Q(b.metric)+","+(j==0?"P50":"P95")+","+N(values[j])+","+N(current)+","+N(pct)+","+assessment);}}}}
            Mark(17,compared==0?"BLOCKED":review>0?"OPEN":"PASS",compared+" comparisons; "+review+" increases >15%; observational, not a controlled proof of causation");
        }
        static void Tick(){
            if(!running||ending)return;
            try{
                double now=EditorApplication.timeSinceStartup;if(now<nextPoll)return;nextPoll=now+.15;
                if(!EditorApplication.isPlaying||EditorApplication.isPaused||EditorApplication.isCompiling||!SparkSentinelProfile.Verified||Free()<3*GiB||errors>0||SceneManager.GetActiveScene().path!=initialScene){Finish("SAFETY_STOP_PLAY_MEMORY_PROFILE_OR_ERROR");return;}
                if(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Direct3D11||QualitySettings.GetQualityLevel()!=quality){Finish("GRAPHICS_OR_QUALITY_CHANGED");return;}
                var size=Handles.GetMainGameViewSize();if(Mathf.RoundToInt(size.x)!=screenWidth||Mathf.RoundToInt(size.y)!=screenHeight){Finish("RESOLUTION_CHANGED");return;}
                if(now>deadline){Finish("PHASE_TIMEOUT_"+phase);return;}
                if(hookInstalled&&now-lastHeartbeat>45){Finish("SENTINEL_FRAME_STALL");return;}
                if(phase!=7&&Busy(perfType,"running")){Finish("EXTERNAL_AUTO_CHECKER_STARTED");return;}
                if(Busy(standaloneHotType,"active")||(phase!=5&&Busy(hotType,"active"))){Finish("EXTERNAL_HOTSPOT_STARTED");return;}
                if(Busy(r60Type,"running")||(phase!=5&&ProfilerDriver.enabled)){Finish("EXTERNAL_PROFILER_STARTED");return;}
                switch(phase){
                    case 0:
                        if(beats>=10&&Identity(initialIndex,initialId))
                        {
                            if(selectedHotspotLevel!=0) StartSelectedHotspot();
                            else if(diagnosticsOnlyRun) StartThermal();
                            else StartPerf();
                        }
                        break;
                    case 1:if(!burn)throw new InvalidOperationException("Thermal fixture lost");if(burn.State==SparkResistorBurn.BurnState.Hot||burn.State==SparkResistorBurn.BurnState.Smoking){Mark(4,"PASS","Native heating; temperature="+N(burn.TemperatureC));burn.SetDissipatedPower(15f);phase=2;deadline=now+30;}else if(burn.IsFailed){Mark(4,"FAIL","Hot state not observed before failure");phase=2;deadline=now+30;}break;
                    case 2:if(!burn)throw new InvalidOperationException("Thermal fixture lost");if(burn.IsFailed&&burn.MeshBurnProgress>.12f)EndThermal();break;
                    case 3:if(!Identity(expectedHotIndex,expectedHotId)){warmStart=now;warmBeats=beats;break;}if(now-lastHeartbeat>2){warmStart=now;warmBeats=beats;break;}if(now-warmStart>=30&&beats-warmBeats>=60){ImageRequest();phase=4;deadline=now+15;warmStart=now;}break;
                    case 4:if(now-warmStart>=3)StartHot();break;
                    case 5:if(!Identity(expectedHotIndex,expectedHotId)){Finish("HOTSPOT_NATIVE_IDENTITY_CHANGED");return;}if(!Busy(hotType,"active"))FinishHot();break;
                    case 6:if(beats-warmBeats>=10&&Identity(initialIndex,initialId))StartThermal();break;
                    case 7:if(!Busy(perfType,"running"))FinishPerf();break;
                }
            }catch(Exception e){status=e.GetType().Name+": "+e.Message;Finish("RUNNER_EXCEPTION_"+e.GetType().Name);}
        }
        static void StartSelectedHotspot()
        {
            var binding=Binding(selectedHotspotLevel);
            int check=selectedHotspotLevel==120?14:15;
            if(!manager.CanStartLevel(binding.nativeIndex)||!manager.StartLevel(binding.nativeIndex))
            {
                Mark(check,"BLOCKED","Selected native level start rejected");
                Finish("SUPPORTED_RUN_FINISHED_WITH_OPEN_TESTS");
                return;
            }
            StartWarm("Level"+selectedHotspotLevel+"_Idle",check,binding.nativeIndex,binding.stableId);
        }
        static void Log(string msg,string stack,LogType type)
        {
            if(!running||ending)return;
            if(type==LogType.Warning)
            {
                warnings++;
                string origin=stack.Split('\n').FirstOrDefault(line=>line.StartsWith("ProjectSpark",StringComparison.Ordinal));
                var key=(msg,origin??"Unity or external system");
                warningDetails[key]=warningDetails.TryGetValue(key,out int count)?count+1:1;
            }
            if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert||
                msg.IndexOf("Screen position out of view frustum",StringComparison.OrdinalIgnoreCase)>=0||
                msg.IndexOf("CompareApproximately(SqrMagnitude(result)",StringComparison.Ordinal)>=0)errors++;
        }
        static void PlayChanged(PlayModeStateChange s){if(running&&s==PlayModeStateChange.ExitingPlayMode)Finish("PLAY_MODE_EXIT");}
        static void Reload(){if(running)Finish("ASSEMBLY_RELOAD");}
        static void Quit(){if(running)Finish("EDITOR_QUIT");}
        static void Finish(string reason){
            if(ending)return;ending=true;running=false;bool cleanup=true;
            EditorApplication.update-=Tick;EditorApplication.playModeStateChanged-=PlayChanged;AssemblyReloadEvents.beforeAssemblyReload-=Reload;EditorApplication.quitting-=Quit;Application.logMessageReceived-=Log;
            try{if(ownPerf&&perfType!=null&&Busy(perfType,"running"))Call(perfType,"Finish",new[]{typeof(string)},"SENTINEL_STOP");}catch{cleanup=false;}
            try{if(ownHot&&hotType!=null&&Busy(hotType,"active"))Call(hotType,"Finish",new[]{typeof(string),typeof(bool)},"SENTINEL_STOP",false);}catch{cleanup=false;}
            try{if(ownPerf&&!string.IsNullOrEmpty(perfFolder)&&Directory.Exists(perfFolder)&&!Directory.Exists(Path.Combine(folder,"Performance"))){CopyFiles(perfFolder,Path.Combine(folder,"Performance"),PerfFiles);for(int i=0;i<PerfLabels.Length;i++){string sub=(i+1).ToString("00",Inv)+"_"+PerfLabels[i];CopyFiles(Path.Combine(perfFolder,sub),Path.Combine(folder,"Performance",sub),new[]{"Samples.csv","CounterAvailability.csv"});}}}catch{cleanup=false;}
            try{if(ownHot&&!string.IsNullOrEmpty(hotFolder)&&Directory.Exists(hotFolder)&&!Directory.Exists(Path.Combine(folder,"Hotspots",currentHotLabel)))CopyFiles(hotFolder,Path.Combine(folder,"Hotspots",currentHotLabel),HotFiles);}catch{cleanup=false;}
            ownPerf=ownHot=false;try{RemoveHook();}catch{cleanup=false;}try{CleanFixture();}catch{cleanup=false;}try{if(backgroundSaved){Application.runInBackground=oldBackground;backgroundSaved=false;}}catch{cleanup=false;}
            try{
                if(string.IsNullOrEmpty(folder)||!Directory.Exists(folder)){status=reason+" | report unavailable";return;}
                if(reason!="SUPPORTED_RUN_FINISHED"&&reason!="SUPPORTED_RUN_FINISHED_WITH_OPEN_TESTS"){
                    int pending=phase==0?2:phase==1?4:phase==2?5:(phase>=3&&phase<=5)?currentHotCheck:-1;
                    if(pending>=0&&pending<checks.Length&&checks[pending].state=="NOT_RUN")Mark(pending,"OPEN","Interrupted: "+reason);
                }
                int valid=0;foreach(var image in images)if(ImageValid(image))valid++;
                int expectedImages=selectedHotspotLevel==0?3:1;
                Mark(18,!captureImages||phase<0?"NOT_RUN":valid==expectedImages?"PASS":"OPEN",valid+"/"+expectedImages+" valid PNG headers; visual quality requires review");
                using(var writer=new StreamWriter(Path.Combine(folder,"Warnings.csv")))
                {
                    writer.WriteLine("Message,Origin,Occurrences");
                    foreach(var warning in warningDetails.OrderBy(w=>w.Key.Origin,StringComparer.Ordinal).ThenBy(w=>w.Key.Message,StringComparer.Ordinal))
                        writer.WriteLine(Q(warning.Key.Message)+","+Q(warning.Key.Origin)+","+warning.Value);
                }
                bool integrity=Audit("IntegrityAfter.csv");Mark(19,integrity?"PASS":"FAIL",Sources.Length+" expected file fingerprints checked");
                bool gates=RemoteV1091Signed.GatesClosed;Mark(20,cleanup&&gates?"PASS":"FAIL","Owned hooks, fixture and background setting cleanup; guardian gates closed="+gates);
                int passed=0,failed=0,blocked=0,open=0,notRun=0;for(int i=0;i<checks.Length;i++){switch(checks[i].state){case "PASS":passed++;break;case "FAIL":failed++;break;case "BLOCKED":blocked++;break;case "OPEN":open++;break;default:notRun++;break;}}
                bool supported=reason=="SUPPORTED_RUN_FINISHED";
                bool supportedPass=supported&&failed==0&&errors==0&&blocked==0&&open==0&&cleanup&&integrity&&gates;
                for(int i=0;i<=20;i++)if(i!=18||captureImages)if(checks[i].state!="PASS")supportedPass=false;
                File.WriteAllLines(Path.Combine(folder,"Completion.txt"),new[]{"Schema=Spark.Sentinel.R65.v1.3","Reason="+reason,"RunMode="+RunMode,"EndUtc="+DateTime.UtcNow.ToString("o"),"Seconds="+N(EditorApplication.timeSinceStartup-startTime),"Passed="+passed,"Failed="+failed,"Blocked="+blocked,"Open="+open,"NotRun="+notRun,"SupportedRunCompleted="+supported,"SupportedChecksPass="+supportedPass,"RuntimeErrorMentions="+errors,"WarningMentions="+warnings,"CleanupOK="+cleanup,"SaveIsolationVerified=false","FullGameplayCertification=false","FullProjectCompilationCertified=false","AndroidPerformanceCertified=false","ProductionReleaseCertified=false","BuildPerformed=false"});
                status=reason+" | PASS "+passed+" | FAIL "+failed+" | BLOCKED "+blocked+" | OPEN "+open+" | NOT_RUN "+notRun;
                // Only our bounded report directory is archived. No raw logs, settings, save data or credentials.
                desktopZip=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"Spark_Sentinel_R653_"+Path.GetFileName(folder)+".zip");
                using(var output=new FileStream(desktopZip,FileMode.CreateNew,FileAccess.Write,FileShare.None))using(var zip=new ZipArchive(output,ZipArchiveMode.Create)){
                    foreach(var path in Directory.GetFiles(folder,"*",SearchOption.AllDirectories)){
                        string rel=path.Substring(folder.Length+1).Replace('\\','/');
                        if(!AllowedReport(rel))continue;
                        var entry=zip.CreateEntry(rel,System.IO.Compression.CompressionLevel.Fastest);using(var target=entry.Open())using(var source=File.OpenRead(path))source.CopyTo(target);
                    }
                }status+=" | Desktop ZIP saved";
            }catch(Exception e){status=reason+" | report/export issue: "+e.GetType().Name+"; use Run-Export-Report.cmd";}
            finally{ending=false;manager=null;approved=null;}
        }
        static bool AllowedReport(string rel){
            if(rel=="Session.txt"||rel=="Completion.txt"||rel=="Verification.csv"||rel=="Preflight.csv"||rel=="IntegrityBefore.csv"||rel=="IntegrityAfter.csv"||rel=="Regression.csv")return true;
            foreach(var image in images)if(captureImages&&rel==image&&ImageValid(image))return true;
            foreach(var n in PerfFiles)if(rel=="Performance/"+n)return true;
            for(int i=0;i<PerfLabels.Length;i++){string p="Performance/"+(i+1).ToString("00",Inv)+"_"+PerfLabels[i]+"/";if(rel==p+"Samples.csv"||rel==p+"CounterAvailability.csv")return true;}
            foreach(var l in new[]{"MainMenu_Idle","Level120_Idle","Level21_Idle"})foreach(var n in HotFiles)if(rel=="Hotspots/"+l+"/"+n)return true;return false;
        }
        sealed class BaselineRow {public readonly string workload,metric;public readonly double p50,p95;public BaselineRow(string w,string m,double a,double b){workload=w;metric=m;p50=a;p95=b;}}
        static readonly BaselineRow[] Baseline={
            new BaselineRow("MainMenu_Idle","FrameDeltaMs",16.9572,29.0745),
            new BaselineRow("MainMenu_Idle","Main Thread",17019500.0000,28404200.0000),
            new BaselineRow("MainMenu_Idle","GC Allocated In Frame",1392017.0000,2446145.0000),
            new BaselineRow("MainMenu_Idle","Total Used Memory",5763629022.0000,5865991109.0000),
            new BaselineRow("MainMenu_Idle","Draw Calls Count",3452.0000,3469.0000),
            new BaselineRow("MainMenu_Idle","SetPass Calls Count",342.0000,343.0000),
            new BaselineRow("MainMenu_Idle","Triangles Count",1395526.0000,1399710.0000),
            new BaselineRow("Level21_Idle","FrameDeltaMs",20.3264,34.1844),
            new BaselineRow("Level21_Idle","Main Thread",20226000.0000,33671500.0000),
            new BaselineRow("Level21_Idle","GC Allocated In Frame",1571639.0000,2641117.0000),
            new BaselineRow("Level21_Idle","Total Used Memory",5749808660.0000,5869867315.0000),
            new BaselineRow("Level21_Idle","Draw Calls Count",4287.0000,4304.0000),
            new BaselineRow("Level21_Idle","SetPass Calls Count",350.0000,351.0000),
            new BaselineRow("Level21_Idle","Triangles Count",2102154.0000,2106338.0000),
            new BaselineRow("Level21_NativeSelectionProbe","FrameDeltaMs",20.2920,48.6105),
            new BaselineRow("Level21_NativeSelectionProbe","Main Thread",20148800.0000,54130100.0000),
            new BaselineRow("Level21_NativeSelectionProbe","GC Allocated In Frame",1580887.0000,2975619.0000),
            new BaselineRow("Level21_NativeSelectionProbe","Total Used Memory",5769825644.0000,5867300580.0000),
            new BaselineRow("Level21_NativeSelectionProbe","Draw Calls Count",4287.0000,4304.0000),
            new BaselineRow("Level21_NativeSelectionProbe","SetPass Calls Count",350.0000,351.0000),
            new BaselineRow("Level21_NativeSelectionProbe","Triangles Count",2101766.0000,2106338.0000),
            new BaselineRow("Level120_Idle","FrameDeltaMs",17.1917,31.1809),
            new BaselineRow("Level120_Idle","Main Thread",17427200.0000,31060200.0000),
            new BaselineRow("Level120_Idle","GC Allocated In Frame",1446145.0000,2753091.0000),
            new BaselineRow("Level120_Idle","Total Used Memory",5952441502.0000,6087708290.0000),
            new BaselineRow("Level120_Idle","Draw Calls Count",2597.0000,2597.0000),
            new BaselineRow("Level120_Idle","SetPass Calls Count",164.0000,164.0000),
            new BaselineRow("Level120_Idle","Triangles Count",980615.0000,980615.0000),
            new BaselineRow("Level120_NativeSelectionProbe","FrameDeltaMs",17.3935,31.8556),
            new BaselineRow("Level120_NativeSelectionProbe","Main Thread",17350100.0000,31259600.0000),
            new BaselineRow("Level120_NativeSelectionProbe","GC Allocated In Frame",1421085.0000,2617591.0000),
            new BaselineRow("Level120_NativeSelectionProbe","Total Used Memory",5947599127.0000,6088575015.0000),
            new BaselineRow("Level120_NativeSelectionProbe","Draw Calls Count",2597.0000,2597.0000),
            new BaselineRow("Level120_NativeSelectionProbe","SetPass Calls Count",164.0000,164.0000),
            new BaselineRow("Level120_NativeSelectionProbe","Triangles Count",980615.0000,980615.0000),
        };
    }

    // Separate diagnostic capture. Never run concurrently with the R6.1.4 benchmark.
    internal static class SparkSentinelOwnedHotspot
    {
        const ulong GiB=1073741824UL;
        const int MaxFrames=12, MaxNodesPerFrame=20000, MaxDepth=80;
        const double CaptureSeconds=8;
        static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
        [StructLayout(LayoutKind.Sequential)] struct MemoryStatus
        { public uint length,load; public ulong totalPhys,availPhys,totalPageFile,availPageFile,totalVirtual,availVirtual,availExtendedVirtual; }
        [DllImport("kernel32.dll",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)] static extern bool GlobalMemoryStatusEx(ref MemoryStatus value);
        static bool active,ownsRecording,cpuBefore,cpuObserved,cpuRequested,recordingRestoredOff;
        static double start,nextCheck,lastProgress;
        static int previousFrame,lastObserved,connection,quality,width,height,errors,warnings,profiledFrames,truncatedFrames;
        static ulong minimumRam;
        static string folder="",status="Idle",scene="",label="";
        static readonly Dictionary<string,Aggregate> totals=new Dictionary<string,Aggregate>(StringComparer.Ordinal);
        sealed class Aggregate { public string path; public double inclusiveBytes,selfMs,totalMs,calls,maxBytes,maxSelf; public int frames; }
        static string Q(string s){return "\""+(s??"").Replace("\"","\"\"").Replace("\r"," ").Replace("\n"," ")+"\"";}
        static string N(double x){return x.ToString("F4",Inv);}
        static ulong Free(){if(Application.platform!=RuntimePlatform.WindowsEditor)throw new InvalidOperationException("Windows Editor required");var m=new MemoryStatus();m.length=(uint)Marshal.SizeOf(typeof(MemoryStatus));if(!GlobalMemoryStatusEx(ref m))throw new InvalidOperationException("RAM query failed");return m.availPhys;}
        static void Begin(string workload)
        {
            if(active)return;
            folder="";ownsRecording=false;cpuObserved=cpuRequested=recordingRestoredOff=false;
            try{
                if(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Direct3D11)throw new InvalidOperationException("Use R5.2 Direct3D11 launcher");
                if(ProfilerDriver.enabled)throw new InvalidOperationException("Stop existing Profiler recording first");
                if(ProfilerDriver.profileEditor||ProfilerDriver.deepProfiling)throw new InvalidOperationException("Select Play Mode; disable Deep Profile");
                cpuBefore=ProfilerDriver.IsAreaEnabled(ProfilerArea.CPU);
                minimumRam=Free();if(minimumRam<5*GiB)throw new InvalidOperationException("At least 5 GiB available RAM required");
                var size=Handles.GetMainGameViewSize();width=Mathf.RoundToInt(size.x);height=Mathf.RoundToInt(size.y);
                if(width<1||height<1)throw new InvalidOperationException("Game View unavailable");
                quality=QualitySettings.GetQualityLevel();scene=SceneManager.GetActiveScene().path;label=workload;
                connection=ProfilerDriver.connectedProfiler;previousFrame=ProfilerDriver.lastFrameIndex;lastObserved=previousFrame;
                errors=warnings=profiledFrames=truncatedFrames=0;totals.Clear();
                folder=Path.Combine(Path.GetDirectoryName(Application.dataPath),"Reports","SparkSentinelOwnedHotspots",DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff",Inv)+"_"+Guid.NewGuid().ToString("N").Substring(0,8));
                Directory.CreateDirectory(folder);
                File.WriteAllLines(Path.Combine(folder,"Session.txt"),new[]{"Schema=Spark.Sentinel.OwnedHotspots.v1","StartUtc="+DateTime.UtcNow.ToString("o"),"WorkloadLabel="+label,"LabelAuthority=SENTINEL_NATIVE_IDENTITY_CHECKED_BEFORE_AFTER","Scene="+scene,"Unity="+Application.unityVersion,"GraphicsAPI="+SystemInfo.graphicsDeviceType,"Resolution="+width+"x"+height,"Quality="+quality,"ConnectionId="+connection,"ConnectionAuthority=USER_ATTESTED_LOCAL_PLAY_MODE","ProfilerBeforeFrame="+previousFrame,"CPUAreaBeforeRecording="+cpuBefore,"CaptureSeconds="+CaptureSeconds,"Scope=Separate diagnostic main-thread hierarchy; retained frames only; not baseline timing","BuildPerformed=false"});
                start=lastProgress=EditorApplication.timeSinceStartup;nextCheck=start;active=true;
                EditorApplication.update+=Tick;EditorApplication.playModeStateChanged+=PlayChanged;AssemblyReloadEvents.beforeAssemblyReload+=Reload;EditorApplication.quitting+=Quit;Application.logMessageReceived+=OnLog;
                ownsRecording=true;ProfilerDriver.enabled=true;if(!ProfilerDriver.IsAreaEnabled(ProfilerArea.CPU)){cpuRequested=true;ProfilerDriver.SetAreaEnabled(ProfilerArea.CPU,true);}status="Recording current workload (8 seconds). Keep Game View visible.";
            }catch(Exception e){if(active)Finish("START_FAILED_"+e.GetType().Name,false);else status="Blocked: "+e.Message;}
        }
        static void OnLog(string message,string stack,LogType type){if(!active)return;if(type==LogType.Warning)warnings++;if(type==LogType.Error||type==LogType.Assert||type==LogType.Exception)errors++;}
        static void PlayChanged(PlayModeStateChange change){if(active&&change!=PlayModeStateChange.EnteredPlayMode)Finish("PLAY_MODE_CHANGED",false);}
        static void Reload(){if(active)Finish("ASSEMBLY_RELOAD",false);}
        static void Quit(){if(active)Finish("EDITOR_QUIT",false);}
        static void Tick()
        {
            if(!active)return;
            try{
                if(!EditorApplication.isPlaying||EditorApplication.isPaused||EditorApplication.isCompiling||errors>0){Finish("PLAY_PAUSE_COMPILE_OR_ERROR",false);return;}
                if(!ProfilerDriver.enabled||ProfilerDriver.connectedProfiler!=connection||ProfilerDriver.profileEditor||ProfilerDriver.deepProfiling ){Finish("PROFILER_CONFIGURATION_CHANGED",false);return;}
                if(!ProfilerDriver.IsAreaEnabled(ProfilerArea.CPU)){Finish("CPU_AREA_UNAVAILABLE_DURING_RECORDING",false);return;}cpuObserved=true;
                double now=EditorApplication.timeSinceStartup;if(now<nextCheck)return;nextCheck=now+.25;
                var size=Handles.GetMainGameViewSize();if(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Direct3D11||Mathf.RoundToInt(size.x)!=width||Mathf.RoundToInt(size.y)!=height||QualitySettings.GetQualityLevel()!=quality||SceneManager.GetActiveScene().path!=scene){Finish("ENVIRONMENT_CHANGED",false);return;}
                minimumRam=Math.Min(minimumRam,Free());if(minimumRam<3*GiB){Finish("LOW_RAM",false);return;}
                int frame=ProfilerDriver.lastFrameIndex;if(frame<lastObserved){Finish("PROFILER_HISTORY_RESET",false);return;}
                if(frame>lastObserved){lastObserved=frame;lastProgress=now;}
                if(now-lastProgress>=5){Finish("PROFILER_FRAME_STALL",false);return;}
                if(now-start>=CaptureSeconds)Finish("CAPTURE_FINISHED",true);
            }catch(Exception e){Finish("CAPTURE_FAILED_"+e.GetType().Name,false);}
        }
        static void Finish(string reason,bool analyze)
        {
            if(!active)return;active=false;
            EditorApplication.update-=Tick;EditorApplication.playModeStateChanged-=PlayChanged;AssemblyReloadEvents.beforeAssemblyReload-=Reload;EditorApplication.quitting-=Quit;Application.logMessageReceived-=OnLog;
            bool cleanup=true;int first=-1,last=-1;
            try{if(ownsRecording){ProfilerDriver.enabled=false;if(cpuRequested&&!cpuBefore&&ProfilerDriver.IsAreaEnabled(ProfilerArea.CPU))ProfilerDriver.SetAreaEnabled(ProfilerArea.CPU,false);recordingRestoredOff=!ProfilerDriver.enabled;cleanup=recordingRestoredOff;ownsRecording=false;}}
            catch{cleanup=false;}
            try{
                if(analyze&&cleanup){
                    first=Math.Max(previousFrame+1,ProfilerDriver.firstFrameIndex);last=Math.Min(lastObserved,ProfilerDriver.lastFrameIndex)-1;
                    if(first<0||last<first){reason="NO_NEW_RETAINED_FRAMES";}
                    else if(Free()<3*GiB){reason="LOW_RAM_BEFORE_ANALYSIS";}
                    else Export(first,last,ref reason);
                }
            }catch(Exception e){reason="ANALYSIS_FAILED_"+e.GetType().Name;}
            finally{
                bool reportWritten=true;try{File.WriteAllLines(Path.Combine(folder,"Completion.txt"),new[]{"Reason="+reason,"CleanupOK="+cleanup,"CPUObservedDuringCapture="+cpuObserved,"CPUAreaEnableRequested="+cpuRequested,"RecordingRestoredOff="+recordingRestoredOff,"FirstRetainedFrame="+first,"LastEligibleFrame="+last,"ProfiledFrames="+profiledFrames,"TruncatedFrames="+truncatedFrames,"MinimumAvailableRAMBytes="+minimumRam,"RuntimeErrors="+errors,"WarningMentions="+warnings,"MainThreadOnly=true","FullGameplayCertification=false","AndroidPerformanceCertified=false","BuildPerformed=false"});}catch{status="Report write failed; inspect local folder";reportWritten=false;}
                if(reportWritten)status=reason+" | Exported frames: "+profiledFrames+" | Cleanup: "+cleanup;
            }
        }
        static void Export(int first,int last,ref string reason)
        {
            int count=Math.Min(MaxFrames,last-first+1);
            using(var rows=new StreamWriter(Path.Combine(folder,"Hierarchy.csv")))
            using(var frames=new StreamWriter(Path.Combine(folder,"Frames.csv"))){
                rows.WriteLine("ProfilerFrame,Thread,MarkerPath,InclusiveGCBytes,SelfTimeMs,InclusiveTimeMs,Calls");frames.WriteLine("ProfilerFrame,Status,Nodes,PlayerLoopRoots");
                for(int i=0;i<count;i++){
                    if(Free()<3*GiB){reason="LOW_RAM_DURING_ANALYSIS";break;}
                    int frame=first+(count==1?0:(int)((long)(last-first)*i/(count-1)));
                    int thread=-1;
                    for(int t=0;t<64;t++){using(var raw=ProfilerDriver.GetRawFrameDataView(frame,t)){if(!raw.valid)break;if(raw.threadName=="Main Thread"){thread=t;break;}}}
                    if(thread<0){frames.WriteLine(frame+",NO_MAIN_THREAD,0,0");continue;}
                    using(var data=ProfilerDriver.GetHierarchyFrameDataView(frame,thread,HierarchyFrameDataView.ViewModes.Default,HierarchyFrameDataView.columnDontSort,false)){
                        if(!data.valid){frames.WriteLine(frame+",INVALID_HIERARCHY,0,0");continue;}
                        var children=new List<int>();data.GetItemChildren(data.GetRootItemID(),children);
                        var local=new Dictionary<string,Aggregate>(StringComparer.Ordinal);int nodes=0,roots=0;bool truncated=false;
                        foreach(int child in children){if(data.GetItemName(child)!="PlayerLoop")continue;roots++;Walk(data,child,"",0,frame,rows,local,ref nodes,ref truncated);}
                        if(roots==0){frames.WriteLine(frame+",NO_PLAYERLOOP_ROOT,0,0");continue;}
                        if(truncated)truncatedFrames++;
                        foreach(var item in local){if(!totals.TryGetValue(item.Key,out var sum)){sum=new Aggregate{path=item.Key};totals.Add(item.Key,sum);}var v=item.Value;sum.frames++;sum.inclusiveBytes+=v.inclusiveBytes;sum.totalMs+=v.totalMs;sum.selfMs+=v.selfMs;sum.calls+=v.calls;sum.maxBytes=Math.Max(sum.maxBytes,v.inclusiveBytes);sum.maxSelf=Math.Max(sum.maxSelf,v.selfMs);}
                        profiledFrames++;frames.WriteLine(frame+","+(truncated?"TRUNCATED":"OK")+","+nodes+","+roots);
                    }
                }
            }
            var list=new List<Aggregate>(totals.Values);
            WriteRanking(list,"TopGC.csv",true);WriteRanking(list,"TopCPU.csv",false);
            if(reason=="CAPTURE_FINISHED"&&(profiledFrames<3||truncatedFrames>0))reason="INCOMPLETE_HIERARCHY_EVIDENCE";
        }
        static void Walk(HierarchyFrameDataView d,int id,string parent,int depth,int frame,StreamWriter rows,Dictionary<string,Aggregate> local,ref int nodes,ref bool truncated)
        {
            if(nodes>=MaxNodesPerFrame||depth>=MaxDepth){truncated=true;return;}nodes++;
            string path=parent.Length==0?d.GetItemName(id):parent+" / "+d.GetItemName(id);
            double gc=d.GetItemColumnDataAsDouble(id,HierarchyFrameDataView.columnGcMemory),self=d.GetItemColumnDataAsDouble(id,HierarchyFrameDataView.columnSelfTime),total=d.GetItemColumnDataAsDouble(id,HierarchyFrameDataView.columnTotalTime),calls=d.GetItemColumnDataAsDouble(id,HierarchyFrameDataView.columnCalls);
            rows.WriteLine(frame+",Main Thread,"+Q(path)+","+N(gc)+","+N(self)+","+N(total)+","+N(calls));
            if(!local.TryGetValue(path,out var a)){a=new Aggregate{path=path};local.Add(path,a);}a.inclusiveBytes+=gc;a.selfMs+=self;a.totalMs+=total;a.calls+=calls;
            var children=new List<int>();d.GetItemChildren(id,children);foreach(int child in children){if(nodes>=MaxNodesPerFrame){truncated=true;break;}Walk(d,child,path,depth+1,frame,rows,local,ref nodes,ref truncated);}
        }
        static void WriteRanking(List<Aggregate> list,string name,bool gc)
        {
            list.Sort((a,b)=>gc?b.inclusiveBytes.CompareTo(a.inclusiveBytes):b.selfMs.CompareTo(a.selfMs));
            using(var w=new StreamWriter(Path.Combine(folder,name))){w.WriteLine("MarkerPath,FramesPresent,AnalyzedFrames,InclusiveGCBytesAcrossFrames,MeanInclusiveGCBytesPerAnalyzedFrame,MaxInclusiveGCBytes,MeanSelfMsPerAnalyzedFrame,MaxSelfMs,MeanInclusiveMsPerAnalyzedFrame,CallsAcrossFrames");int n=0;foreach(var a in list){if((gc?a.inclusiveBytes:a.selfMs)<=0)continue;if(n++>=100)break;double denom=Math.Max(1,profiledFrames);w.WriteLine(Q(a.path)+","+a.frames+","+profiledFrames+","+N(a.inclusiveBytes)+","+N(a.inclusiveBytes/denom)+","+N(a.maxBytes)+","+N(a.selfMs/denom)+","+N(a.maxSelf)+","+N(a.totalMs/denom)+","+N(a.calls));}}
        }
    }
}
#endif
