#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum Codec {
    Hevc,
    Avc,
}

#[derive(Debug, Clone, PartialEq, Eq)]
pub struct KeyFrame {
    pub codec: Codec,
    pub decoder_config: Vec<u8>,
    pub data: Vec<u8>,
}
